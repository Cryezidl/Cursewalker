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
        private float coyoteTimer;
        private float jumpBufferTimer;

        public bool IsGrounded => isGrounded;
        public PlayerState State { get; private set; } = PlayerState.Idle;

        ///  1 = смотрит вправо, -1 = влево. Понадобится для атаки и разворота спрайта. 
        public int FacingDirection { get; private set; } = 1;

        public event Action<PlayerState> StateChanged;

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

            // Базой скорости и высоты прыжка служит конфиг. Баффы и проклятия потом накладываются модификаторами.
            // Скорость и высота применяются один раз при старте. Остальное в конфиге подхватывается на лету.
            player.Stats.SetBase(StatsType.MovementSpeed, config.MaxSpeed);
            player.Stats.SetBase(StatsType.JumpHeight, config.jumpHeight);
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector2 velocity = rb.linearVelocity;
            float moveX = ReadMoveX();

            UpdateGrounded(velocity.y);
            UpdateTimers(dt);
            UpdateFacing(moveX);

            velocity.x = CalculateHorizontalVelocity(velocity.x, moveX, dt);
            velocity.y = CalculateVerticalVelocity(velocity.y, dt);

            rb.linearVelocity = velocity;
            UpdateState(velocity);
        }

        //=========================================ВВОД=================================================

        private void OnJumpPressed()
        {
            // Запоминаем нажатие. Прыгнем в FixedUpdate, как только это позволят условия.
            jumpBufferTimer = config.jumpBufferTime;
        }

        private float ReadMoveX()
        {
            float x = input.Move.x;
            return Mathf.Abs(x) < 0.01f ? 0f : x;
        }

        //=========================================ПРОВЕРКИ=================================================

        private void UpdateGrounded(float velocityY)
        {
            Bounds bounds = bodyCollider.bounds;
            Vector2 boxSize = new Vector2(bounds.size.x * groundCheckWidthScale, bounds.size.y);

            bool touchesGround = Physics2D.BoxCast(
                bounds.center, boxSize, 0f, Vector2.down, groundCheckDistance, groundLayer);

            // Пока летим вверх, землёй не считаем. Иначе в первый шаг после прыжка
            // проверка ещё видит землю под ногами, и персонаж «приземлится» посреди взлёта.
            isGrounded = touchesGround && velocityY <= 0.1f;
        }

        private void UpdateTimers(float dt)
        {
            coyoteTimer = isGrounded ? config.coyoteTime : Mathf.Max(0f, coyoteTimer - dt);
            jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - dt);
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
            if (input.RunHeld) maxSpeed *= config.runMultiplier;

            float target = moveX * maxSpeed;

            // Какое из трёх времён использовать: отпустили стик, разворот или обычный разгон.
            float time;
            if (moveX == 0f) time = config.decelerationTime;
            else if (current != 0f && Mathf.Sign(current) != Mathf.Sign(moveX)) time = config.turnTime;
            else time = config.accelerationTime;

            // Ускорение считается от максимальной скорости (вариант А): при любых баффах скорости
            // разгон до максимума занимает те же доли секунды, меняется только темп.
            float acceleration = maxSpeed / time;
            if (!isGrounded) acceleration *= config.airControl;

            // MoveTowards двигает число к цели не больше чем на заданный шаг: скорость нарастает постепенно.
            return Mathf.MoveTowards(current, target, acceleration * dt);
        }

        private float CalculateVerticalVelocity(float current, float dt)
        {
            // Высота прыжка берётся из статов, поэтому бафф «+20% высоты» работает сам.
            // Время подъёма фиксировано, значит прыжок остаётся «таким же по ощущению», просто выше.
            float height = player.Stats.Get(StatsType.JumpHeight);
            float riseTime = config.riseTime;
            float gravity = 2f * height / (riseTime * riseTime);
            float jumpVelocity = 2f * height / riseTime;

            // Прыжок: нажатие уже есть (или было недавно) и стояли на земле (или сошли с неё недавно).
            if (jumpBufferTimer > 0f && coyoteTimer > 0f)
            {
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
                return jumpVelocity;
            }

            if (current > 0f)
            {
                // Летим вверх. Если кнопку отпустили, гравитация усиливается, и прыжок получается ниже.
                if (!input.JumpHeld) gravity *= config.jumpCutMultiplier;
            }
            else
            {
                gravity *= config.fallGravityMultiplier;
            }

            return Mathf.Max(current - gravity * dt, -config.maxFallSpeed);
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

#if UNITY_EDITOR
        // Отладочная надпись в углу экрана. Работает только в редакторе, в билд не попадает.
        private void OnGUI()
        {
            if (rb == null) return;
            GUI.Label(new Rect(10, 10, 400, 60),
                $"State: {State}   Grounded: {isGrounded}\nVelocity: {rb.linearVelocity}");
        }
#endif
    }
}