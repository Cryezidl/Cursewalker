using System;
using TCT.Core;
using UnityEngine;

namespace TCT.Gameplay
{
    public enum PlayerState
    {
        Idle,
        Run,
        Jump,
        Fall,
    }

    ///  
    /// Только движение игрока. Статы берёт у Player, ввод у PlayerInputReader, числа у MovementConfig.
    /// Физика целиком в FixedUpdate (она идёт с постоянным шагом, по умолчанию 0.02 с).
    ///  
    [RequireComponent(typeof(Rigidbody2D), typeof(Player), typeof(PlayerInputReader))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private MovementConfig config;

        [Header("Проверка земли")]
        [Tooltip("Слои, которые считаются землёй. Слой самого игрока сюда добавлять нельзя.")]
        [SerializeField] private LayerMask groundLayer;

        [Tooltip("Ширина проверяемой области относительно ширины коллайдера. Меньше 1, чтобы стена сбоку не считалась землёй.")]
        [SerializeField, Range(0.5f, 1f)] private float groundCheckWidthScale = 0.9f;

        [Tooltip("Насколько ниже коллайдера искать землю, в юнитах.")]
        [SerializeField, Min(0.01f)] private float groundCheckDistance = 0.05f;

        private Rigidbody2D rb;
        private Collider2D bodyCollider;
        private Player player;
        private PlayerInputReader input;

        private bool isGrounded;
        private double coyoteUntil = double.NegativeInfinity;
        private double jumpBufferedUntil = double.NegativeInfinity;
        private bool airJumpAvailable = true;
        private bool jumpActive;
        private bool jumpCut;
        private bool locomotionBlocked;
        private float configuredSpeed;
        private float configuredJumpHeight;
        private readonly RaycastHit2D[] combatTravelHits = new RaycastHit2D[12];
        private ContactFilter2D combatTravelFilter;
        private ContactFilter2D groundContactFilter;
        private float dashTime, dashSpeed, dashStartsAt;
        private float knockbackTime, knockbackSpeed, knockbackDeceleration;
        private float attackStepTime, attackStepSpeed;
        private Vector2 attackStepDirection;
        private bool holdAttackHeight;
        private float? heldVerticalVelocity;
        private bool airDashUsed;
        private bool dashTravelApplied;
        internal bool HasCombatDashTravel { get; private set; }
        internal Vector2 CombatDashTravelStart { get; private set; }
        internal Vector2 CombatDashTravelEnd { get; private set; }

        public bool IsGrounded => isGrounded;
        internal float FeetY => bodyCollider.bounds.min.y;
        internal float BodyHeight => bodyCollider.bounds.size.y;
        internal float BodyHalfWidth => bodyCollider.bounds.extents.x;
        internal bool Guarding { get; set; }
        public PlayerState State { get; private set; } = PlayerState.Idle;

        ///  1 = смотрит вправо, -1 = влево. Понадобится для атаки и разворота спрайта. 
        public int FacingDirection { get; private set; } = 1;
        public int AimDirection => ReadMoveX() switch { > 0f => 1, < 0f => -1, _ => FacingDirection };

        public event Action<PlayerState> StateChanged;
        internal event Action Landed;

        //=========================================UNITY=================================================

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponent<Collider2D>();
            player = GetComponent<Player>();
            input = GetComponent<PlayerInputReader>();

            if (bodyCollider == null)
            {
                Debug.LogError($"{name}: нужен Collider2D (например, BoxCollider2D).", this);
            }

            // Гравитацию считаем сами (она зависит от высоты прыжка), поэтому встроенную выключаем.
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate; // плавная картинка между шагами физики
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            combatTravelFilter.SetLayerMask(groundLayer.value | LayerMask.GetMask("BossBody"));
            combatTravelFilter.useTriggers = false;
            groundContactFilter = combatTravelFilter;
            groundContactFilter.SetNormalAngle(55f, 125f);

            // Без трения персонаж «прилипает» к стене, если прыгать, прижавшись к ней.
            rb.sharedMaterial = new PhysicsMaterial2D("PlayerNoFriction") { friction = 0f, bounciness = 0f };
        }

        private void OnEnable()
        {
            input.JumpPressed += OnJumpPressed;
        }

        private void OnDisable()
        {
            input.JumpPressed -= OnJumpPressed;
            ResetCombatDash();
            ResetKnockback();
            CancelAttackStep();
            ResetJump();
            locomotionBlocked = false;
        }

        // Start, а не Awake: Awake у Player (где создаётся Stats) и у этого компонента идут в неопределённом порядке.
        // Все Start выполняются только после всех Awake, так что Stats гарантированно существует.
        private void Start()
        {
            if (config == null)
            {
                Debug.LogError($"{name}: не назначен MovementConfig. Движение отключено.", this);
                enabled = false;
                return;
            }

            ApplyMovementStats();
        }

        private void ApplyMovementStats()
        {
            configuredSpeed = config.MaxSpeed;
            configuredJumpHeight = config.jumpHeight;
            player.Stats.SetBase(StatsType.MovementSpeed, configuredSpeed);
            player.Stats.SetBase(StatsType.JumpHeight, configuredJumpHeight);
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            double now = Time.fixedTimeAsDouble;

            if (configuredSpeed != config.MaxSpeed || configuredJumpHeight != config.jumpHeight)
                ApplyMovementStats();

            bool dashTravelling = dashTime > 0f && Time.fixedTime >= dashStartsAt;
            if (dashTravelApplied && !dashTravelling) CancelCombatDash();

            Vector2 velocity = rb.linearVelocity;

            bool wasGrounded = isGrounded;
            UpdateGrounded(velocity.y);
            if (isGrounded)
            {
                airDashUsed = false;
                airJumpAvailable = true;
                coyoteUntil = now + config.coyoteTime;
                jumpActive = false;
                if (!wasGrounded) Landed?.Invoke();
            }
            if (dashTravelling)
            {
                MoveCombatDash(dt);
                return;
            }

            bool pushed = knockbackTime > 0f;
            float moveX = locomotionBlocked || pushed ? 0f : ReadMoveX();
            UpdateFacing(moveX);
            velocity.x = pushed ? AdvanceKnockback(dt) :
                locomotionBlocked ? 0f : CalculateHorizontalVelocity(velocity.x, moveX, dt);
            velocity.y = CalculateVerticalVelocity(velocity.y, dt, now);

            rb.linearVelocity = velocity;
            if (!pushed && attackStepTime > 0f) MoveAttackStep(dt);
            UpdateState(velocity);
        }

        // Для приёмов, которые блокируют обычное движение и прыжок, пока идёт анимация.
        internal void SetLocomotionBlocked(bool blocked)
        {
            locomotionBlocked = blocked;
            if (blocked) jumpBufferedUntil = double.NegativeInfinity;
        }

        internal void HoldForCinematic()
        {
            ResetCombatDash();
            ResetKnockback();
            CancelAttackStep();
            SetLocomotionBlocked(true);
        }

        internal void StartAttackStep(Vector2 direction, float distance, float duration)
        {
            attackStepDirection = direction;
            attackStepTime = Mathf.Max(duration, 0.01f);
            attackStepSpeed = distance / attackStepTime;
        }

        internal void CancelAttackStep() => attackStepTime = 0f;

        internal void StartKnockback(float distance, float duration)
        {
            if (distance == 0f) return;

            CancelCombatDash();
            CancelAttackStep();
            knockbackTime = duration;
            knockbackSpeed = 2f * distance / duration;
            knockbackDeceleration = knockbackSpeed / duration;
        }

        private float AdvanceKnockback(float dt)
        {
            float step = Mathf.Min(dt, knockbackTime);
            float travel = (knockbackSpeed - 0.5f * knockbackDeceleration * step) * step;
            float direction = Mathf.Sign(travel);
            float distance = LimitCombatTravel(Vector2.right * direction, Mathf.Abs(travel), out bool blocked);
            knockbackSpeed -= knockbackDeceleration * step;
            knockbackTime = blocked ? 0f : knockbackTime - step;
            return direction * distance / dt;
        }

        internal void ResetKnockback() => knockbackTime = 0f;

        internal void SetAttackHeightHold(bool active)
        {
            holdAttackHeight = active;
            if (active || !heldVerticalVelocity.HasValue) return;

            var velocity = rb.linearVelocity;
            velocity.y = Mathf.Min(0f, heldVerticalVelocity.Value);
            rb.linearVelocity = velocity;
            heldVerticalVelocity = null;
        }

        internal bool TryPogo(float height)
        {
            if (isGrounded || height <= 0f) return false;

            CancelAttackStep();
            SetAttackHeightHold(false);
            jumpActive = false;
            coyoteUntil = double.NegativeInfinity;
            Vector2 velocity = rb.linearVelocity;
            float gravity = JumpGravity(player.Stats.Get(StatsType.JumpHeight), config.riseTime);
            // Gravity is applied before displacement on the next physics step.
            velocity.y = Mathf.Sqrt(2f * gravity * height) + 0.5f * gravity * Time.fixedDeltaTime;
            rb.linearVelocity = velocity;
            return true;
        }

        private void MoveAttackStep(float dt)
        {
            float travelTime = Mathf.Min(attackStepTime, dt);
            float distance = LimitCombatTravel(attackStepDirection, attackStepSpeed * travelTime, out bool blocked);
            rb.position += attackStepDirection * distance;
            attackStepTime = blocked ? 0f : attackStepTime - travelTime;
        }

        internal bool TryStartCombatDash(int direction, float speed, float time, float startsAt)
        {
            if (!isActiveAndEnabled || dashTime > 0f || knockbackTime > 0f) return false;
            bool inAir = !isGrounded || rb.linearVelocity.y > 0.1f;
            if (inAir && airDashUsed) return false;

            if (dashTravelApplied) CancelCombatDash();
            airDashUsed = inAir;
            CancelAttackStep();
            FacingDirection = direction;
            HasCombatDashTravel = false;
            dashTime = time;
            dashStartsAt = startsAt;
            dashSpeed = speed * direction;
            jumpBufferedUntil = coyoteUntil = double.NegativeInfinity;
            return true;
        }

        private void MoveCombatDash(float dt)
        {
            float direction = Mathf.Sign(dashSpeed);
            float distance = LimitCombatTravel(Vector2.right * direction, Mathf.Abs(dashSpeed) * Mathf.Min(dashTime, dt), out bool blocked);
            if (!HasCombatDashTravel) CombatDashTravelStart = rb.position;
            CombatDashTravelEnd = rb.position + Vector2.right * (direction * distance);
            HasCombatDashTravel = true;
            rb.linearVelocity = new Vector2(direction * distance / dt, 0f);
            dashTravelApplied = true;
            jumpActive = false;
            dashTime = blocked ? 0f : Mathf.Max(0f, dashTime - dt);
            UpdateState(rb.linearVelocity);
        }

        private float LimitCombatTravel(Vector2 direction, float distance, out bool blocked)
        {
            const float skin = 0.025f;
            int hits = rb.Cast(direction, combatTravelFilter, combatTravelHits, distance + skin);
            blocked = false;
            for (int i = 0; i < hits; i++)
            {
                RaycastHit2D hit = combatTravelHits[i];
                if (Vector2.Dot(hit.normal, direction) > -0.5f) continue;
                blocked = true;
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - skin));
            }

            return distance;
        }

        internal void CancelCombatDash()
        {
            if (dashTravelApplied) rb.linearVelocity = Vector2.zero;
            dashTravelApplied = false;
            dashTime = 0f;
        }

        internal void ResetCombatDash()
        {
            CancelCombatDash();
            airDashUsed = false;
        }

        internal void ResetJump()
        {
            isGrounded = false;
            airJumpAvailable = true;
            jumpActive = false;
            jumpCut = false;
            holdAttackHeight = false;
            heldVerticalVelocity = null;
            coyoteUntil = jumpBufferedUntil = double.NegativeInfinity;
        }

        internal bool IsAttackObstructed(Vector2 origin, Vector2 target) =>
            Physics2D.Linecast(origin, target, groundLayer).collider != null;

        //=========================================ВВОД=================================================

        private void OnJumpPressed()
        {
            if (!config || locomotionBlocked || Time.timeScale <= 0f) return;

            // Даже при выключенном буфере нажатие должно дойти до следующего шага физики.
            jumpBufferedUntil = Math.Max(Time.timeAsDouble + config.jumpBufferTime,
                Time.fixedTimeAsDouble + Time.fixedDeltaTime);
        }

        private float ReadMoveX()
        {
            float x = input.Move.x;
            return config && Mathf.Abs(x) < config.moveDeadzone ? 0f : x;
        }

        //=========================================ПРОВЕРКИ=================================================

        private void UpdateGrounded(float velocityY)
        {
            Bounds bounds = bodyCollider.bounds;
            Vector2 boxSize = new Vector2(bounds.size.x * groundCheckWidthScale, bounds.size.y);

            bool touchesGround = Physics2D.BoxCast(
                bounds.center, boxSize, 0f, Vector2.down, groundContactFilter, combatTravelHits, groundCheckDistance) > 0;

            // Пока летим вверх, землёй не считаем. Иначе в первый шаг после прыжка
            // проверка ещё видит землю под ногами, и персонаж «приземлится» посреди взлёта.
            isGrounded = touchesGround && velocityY <= 0.1f;
        }

        private void UpdateFacing(float moveX)
        {
            if (moveX > 0f) FacingDirection = 1;
            else if (moveX < 0f) FacingDirection = -1;
        }

        //=========================================ДВИЖЕНИЕ=================================================

        private float CalculateHorizontalVelocity(float current, float moveX, float dt)
        {
            float maxSpeed = player.Stats.Get(StatsType.MovementSpeed);
            if (maxSpeed <= 0f) return 0f;

            bool holdingHeight = !isGrounded && holdAttackHeight;
            if (Guarding) maxSpeed *= config.guardSpeedMultiplier;

            if (!isGrounded)
            {
                maxSpeed *= holdingHeight ? config.airAttackSpeedMultiplier : config.airSpeedMultiplier;
                current = Mathf.Clamp(current, -maxSpeed, maxSpeed);
            }

            float target = moveX * maxSpeed;
            bool turning = current * target < 0f;
            if (turning || Mathf.Abs(target) < Mathf.Abs(current))
            {
                float brakeTime = turning ? config.turnTime : config.decelerationTime;
                float brakeControl = isGrounded ? 1f : config.airControl;
                return Mathf.MoveTowards(current, turning ? 0f : target,
                    maxSpeed * (dt / brakeTime) * brakeControl);
            }

            float accelerationTime = isGrounded ? config.accelerationTime : config.airAccelerationTime;
            return Mathf.MoveTowards(current, target, maxSpeed / accelerationTime * dt);
        }

        private static float JumpGravity(float height, float riseTime) => 2f * height / (riseTime * riseTime);

        private float CalculateVerticalVelocity(float current, float dt, double now)
        {
            // Высота прыжка берётся из статов, поэтому бафф «+20% высоты» работает сам.
            // Время подъёма фиксировано, значит прыжок остаётся «таким же по ощущению», просто выше.
            float height = player.Stats.Get(StatsType.JumpHeight);
            float riseTime = config.riseTime;
            float gravity = JumpGravity(height, riseTime);
            float jumpVelocity = 2f * height / riseTime;

            bool groundJump = isGrounded || now <= coyoteUntil;
            if (!locomotionBlocked && now <= jumpBufferedUntil && dashTime <= 0f && (groundJump || airJumpAvailable))
            {
                jumpBufferedUntil = coyoteUntil = double.NegativeInfinity;
                isGrounded = false;
                SetAttackHeightHold(false);
                jumpActive = true;
                jumpCut = !input.JumpHeld;
                if (groundJump) return jumpVelocity;

                airJumpAvailable = false;
                return jumpVelocity * Mathf.Sqrt(config.airJumpHeightScale);
            }

            if (isGrounded) heldVerticalVelocity = null;
            else if (holdAttackHeight)
            {
                heldVerticalVelocity ??= current;
                return 0f;
            }

            bool rising = current > 0f;
            float gravityScale = rising ? 1f : config.fallGravityMultiplier;
            if (jumpActive)
            {
                if (!input.JumpHeld) jumpCut = true;
                if (rising && jumpCut) gravityScale = config.jumpCutMultiplier;
                else if (!jumpCut)
                    gravityScale = Mathf.SmoothStep(config.apexGravityMultiplier, gravityScale,
                        Mathf.Abs(current) / config.apexSpeed);
            }

            return Mathf.Max(current - gravity * gravityScale * dt, -config.maxFallSpeed);
        }

        //=========================================СОСТОЯНИЕ=================================================

        private void UpdateState(Vector2 velocity)
        {
            PlayerState next;

            if (!isGrounded) next = velocity.y > 0f ? PlayerState.Jump : PlayerState.Fall;
            else next = Mathf.Abs(velocity.x) > 0.1f ? PlayerState.Run : PlayerState.Idle;

            if (next == State) return;

            State = next;
            StateChanged?.Invoke(next);
        }
    }
}
