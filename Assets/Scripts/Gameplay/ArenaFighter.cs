using System.Collections.Generic;
using TCT.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TCT.Gameplay
{
    public enum HitOutcome { Ignored, Blocked, Landed }

    [RequireComponent(typeof(PlayerController), typeof(Player))]
    public sealed class ArenaFighter : MonoBehaviour
    {
        private enum State { Idle, Attack1, Attack2, Attack3, Launch, Slam, Dash, Spin, BloodCircle, Hook }
        private enum Phase { Startup, Active, Recovery }

        [SerializeField] private ArenaSentinel opponent;
        [SerializeField] private LayerMask hurtboxLayers;
        [SerializeField] private CombatSettings settings = new();
        [SerializeField] private CombatCameraShake cameraShake;

        private readonly List<Collider2D> contacts = new();
        private readonly HashSet<IMeleeTarget> hitTargets = new();
        private readonly HashSet<BloodEnemy> hookTargets = new();
        private readonly List<(BloodEnemy enemy, float distance)> hookCandidates = new();
        private ArenaHeroVisuals visuals;
        private DemoExpedition expedition;
        private Player player;
        private PlayerController movement;
        private Rigidbody2D body;
        private InputAction strike, dash, guard, sweep, circle, weaponSkill, aimUp, aimDown, heal;
        private ContactFilter2D hurtboxFilter;
        private WeaponDefinition attackWeapon, comboWeapon;
        private State state, nextCombo, comboAfterDirectional;
        private AttackMove move;
        private Vector2 direction, bufferedAim;
        private int facing, bufferedFacing, airAttackCount;
        private bool airComboConfirmed, airDirectionalUsed, airSpecialUsed, groundedStrike;
        private float attackStarted, strikeDamage, criticalChance, criticalMultiplier, executionChance, comboUntil;
        private KillingBlow attackLoot;
        private float strikeUntil = -1f, dashUntil = -1f, spinUntil = -1f, weaponSkillUntil = -1f;
        private float nextDash, nextSweep, nextHook, invulnerableUntil, guardFlashUntil, stunnedUntil;
        private Vector2 lastDashSample;
        private bool damagingDash, sampledDash;
        private float hitstopUntil, timeBeforeHitstop;
        private bool hitstopActive, sampledActive, playedImpact, gainedHealingCharge;
        private float curseUntil = -1f, nextBloodCircle;
        private float circlePressedAt = -1f;
        private bool heldCircle, chargedSpin;
        private int circleInputFrame = -1;
        private float nextHealingTick, nextHealAllowed;

        public float Health { get; private set; }
        public float MaxHealth => player.Stats.Get(StatsType.Health);
        public bool Defeated => Health <= 0f;
        public bool IsGuarding => movement && movement.Guarding;
        public WeaponDefinition VisibleWeapon => state == State.Idle ? expedition.Equipped : attackWeapon;
        internal int HealingCharge { get; private set; }
        internal int MaxHealingCharge => Mathf.Max(1, settings.healingCapacity);
        internal bool IsHealing { get; private set; }
        internal float HealingCooldownRemaining => Mathf.Max(0f, nextHealAllowed - Time.time);
        internal float HookCooldownRemaining => Mathf.Max(0f, nextHook - Time.time);

        private bool CanContinueHealing => HealingCharge > 0 && Health < MaxHealth;
        private bool IsComboAttack => state is State.Attack1 or State.Attack2 or State.Attack3;
        private bool IsDirectionalAttack => state is State.Launch or State.Slam;
        private bool CanLinkAttacks => IsComboAttack || IsDirectionalAttack;
        private bool IsGroundLauncher => groundedStrike && state == State.Launch;

        private void Awake()
        {
            visuals = GetComponent<ArenaHeroVisuals>();
            expedition = GetComponent<DemoExpedition>();
            player = GetComponent<Player>();
            movement = GetComponent<PlayerController>();
            body = GetComponent<Rigidbody2D>();
            strike = new InputAction("Strike", InputActionType.Button, "<Mouse>/leftButton");
            strike.AddBinding("<Keyboard>/j");
            dash = new InputAction("Dash", InputActionType.Button, "<Keyboard>/leftShift");
            dash.AddBinding("<Keyboard>/rightShift");
            dash.AddBinding("<Keyboard>/k");
            guard = new InputAction("Guard", InputActionType.Button, "<Mouse>/rightButton");
            sweep = new InputAction("Sweep", InputActionType.Button, "<Keyboard>/q");
            circle = new InputAction("Blood Circle", InputActionType.Button, "<Keyboard>/1");
            circle.AddBinding("<Keyboard>/numpad1");
            weaponSkill = new InputAction("Weapon Skill", InputActionType.Button, "<Keyboard>/e");
            aimUp = new InputAction("Aim Up", InputActionType.Button, "<Keyboard>/w");
            aimUp.AddBinding("<Keyboard>/upArrow");
            aimDown = new InputAction("Aim Down", InputActionType.Button, "<Keyboard>/s");
            aimDown.AddBinding("<Keyboard>/downArrow");
            heal = new InputAction("Heal", InputActionType.Button, "<Keyboard>/leftCtrl");
            heal.AddBinding("<Keyboard>/rightCtrl");
            hurtboxFilter.SetLayerMask(hurtboxLayers);
            hurtboxFilter.useTriggers = true;
        }

        private void OnEnable()
        {
            movement.Landed += ResetAirAttacks;
            if (movement.IsGrounded) ResetAirAttacks();
            strike?.Enable();
            dash?.Enable();
            guard?.Enable();
            sweep?.Enable();
            circle?.Enable();
            weaponSkill?.Enable();
            aimUp?.Enable();
            aimDown?.Enable();
            heal?.Enable();
        }

        private void OnDisable()
        {
            CancelPulses();
            movement.Landed -= ResetAirAttacks;
            strike?.Disable();
            dash?.Disable();
            guard?.Disable();
            sweep?.Disable();
            circle?.Disable();
            weaponSkill?.Disable();
            aimUp?.Disable();
            aimDown?.Disable();
            heal?.Disable();
            IsHealing = false;
            ClearImpact();
            StopAttack();
            ClearInputs();
            SetGuard(false, Time.time);
            ClearCombo();
        }

        private void OnDestroy()
        {
            strike?.Dispose();
            dash?.Dispose();
            guard?.Dispose();
            sweep?.Dispose();
            circle?.Dispose();
            weaponSkill?.Dispose();
            aimUp?.Dispose();
            aimDown?.Dispose();
            heal?.Dispose();
        }


        private void Update()
        {
            if (hitstopActive && Time.unscaledTime >= hitstopUntil) EndHitstop();
            if (expedition.MenuBlocksGameplay || expedition.BelfryIntroActive || Defeated || !expedition.Equipped)
            {
                circlePressedAt = spinUntil = curseUntil = -1f;
                return;
            }

            float now = Time.time;
            if (now < stunnedUntil) return;
            if (heal.WasPressedThisFrame()) TryStartHealing(now);

            if (state == State.Idle)
            {
                if (!hitstopActive) UpdateIdle(now);
                return;
            }

            float elapsed = now - attackStarted;
            Phase phase = elapsed < move.startup ? Phase.Startup :
                elapsed < move.ContactEnd ? Phase.Active : Phase.Recovery;
            bool canBuffer = !guard.IsPressed();
            if (canBuffer && (CanLinkAttacks || state == State.Hook))
                BufferInputs(now, phase == Phase.Recovery || (state == State.Hook && phase == Phase.Active));
            if (hitstopActive) return;

            if (state == State.Dash)
            {
                if (damagingDash) ResolveDashTravel();
            }
            // Sample once even if a slow frame crosses the entire active window.
            else if (phase == Phase.Active || (phase == Phase.Recovery && !sampledActive))
            {
                if (state != State.Hook) ResolveContacts(expedition.InHub);
                else if (!sampledActive && !expedition.InHub) ResolveHook();
                sampledActive = true;
            }
            visuals.ShowStrikeEffect(move, facing, direction, (elapsed - move.startup) / move.active);
            if (hitstopActive) return;

            if (phase == Phase.Recovery && CanLinkAttacks && canBuffer && elapsed < move.Duration)
            {
                if (elapsed - move.ContactEnd >= move.cancelDelay && TryStartSpecial(now)) return;
                State followUp = FollowUp();
                if (followUp == State.Idle && IsDirectionalAttack) followUp = State.Attack1;
                float linkTime = move.Duration - Mathf.Min(move.comboLead, move.recovery);
                if (attackWeapon == expedition.Equipped && elapsed >= linkTime &&
                    TryStartBufferedStrike(followUp, now)) return;
            }

            if (elapsed < move.Duration) return;
            nextCombo = FollowUp();
            comboUntil = attackStarted + move.Duration + settings.comboTimeout;
            comboWeapon = attackWeapon;
            StopAttack();
            UpdateIdle(now);
        }

        private void UpdateIdle(float now)
        {
            if (now > comboUntil || comboWeapon != expedition.Equipped) ClearCombo();
            bool guarding = guard.IsPressed();
            SetGuard(guarding, now);
            if (guarding)
            {
                ClearInputs();
                return;
            }

            BufferInputs(now, true);
            if (TryStartSpecial(now)) return;
            TryStartBufferedStrike(nextCombo == State.Idle ? State.Attack1 : nextCombo, now);
        }

        private bool TryStartBufferedStrike(State nextBasic, float now)
        {
            if (strikeUntil < now) return false;

            bool airborne = !movement.IsGrounded;
            if (airborne && airSpecialUsed) return false;
            if (!airborne && bufferedAim.y < 0f) return false;

            State next = nextBasic;
            if (bufferedAim.y != 0f)
            {
                if (airborne && airDirectionalUsed) return false;

                comboAfterDirectional = nextBasic;
                next = bufferedAim.y > 0f ? State.Launch : State.Slam;
            }
            else if (airborne)
            {
                if (airAttackCount >= settings.airAttackLimit || (airAttackCount > 0 && !airComboConfirmed))
                    return false;
                if (airAttackCount == 0 && next != State.Idle) next = State.Attack1;
            }

            if (next == State.Idle) return false;
            BeginAttack(next, bufferedAim, bufferedFacing, now);
            return true;
        }

        private void TryStartHealing(float now)
        {
            if (IsHealing || now < nextHealAllowed || !CanContinueHealing) return;

            IsHealing = true;
            nextHealingTick = now + Mathf.Max(0.01f, settings.healingTickInterval);
            nextHealAllowed = now + settings.healingCooldown;
        }

        private void LateUpdate()
        {
            if (!IsHealing || expedition.MenuBlocksGameplay) return;

            // Hits are resolved in Update, before a healing tick can spend a charge.
            float now = Time.time;
            float interval = Mathf.Max(0.01f, settings.healingTickInterval);
            while (now >= nextHealingTick && CanContinueHealing)
            {
                HealingCharge--;
                Health = Mathf.Min(MaxHealth, Health + settings.healingPerTick);
                nextHealingTick += interval;
            }

            if (!CanContinueHealing) IsHealing = false;
        }

        private State FollowUp()
        {
            if (!groundedStrike && IsComboAttack && !airComboConfirmed) return State.Idle;

            var moveset = attackWeapon.moveset;
            return state switch
            {
                State.Attack1 when moveset && moveset.combo.Length > 1 => State.Attack2,
                State.Attack1 when moveset && moveset.finisher.Duration > 0f => State.Attack3,
                State.Attack2 when moveset && moveset.finisher.Duration > 0f => State.Attack3,
                State.Launch or State.Slam => comboAfterDirectional,
                _ => State.Idle
            };
        }

        private void BufferInputs(float now, bool allowStrike)
        {
            if (allowStrike && strike.WasPressedThisFrame())
            {
                float bufferFrom = state == State.Hook ? attackStarted + move.Duration : now;
                strikeUntil = bufferFrom + settings.attackBuffer;
                bufferedFacing = movement.AimDirection;
                int vertical = (aimUp.IsPressed() ? 1 : 0) - (aimDown.IsPressed() ? 1 : 0);
                bufferedAim = vertical == 0 ? Vector2.right * bufferedFacing : Vector2.up * vertical;
            }

            if (dash.WasPressedThisFrame()) dashUntil = now + settings.specialBuffer;
            if (sweep.WasPressedThisFrame()) spinUntil = now + settings.specialBuffer;
            BufferCircle(now);
            if (weaponSkill.WasPressedThisFrame()) weaponSkillUntil = now + settings.specialBuffer;
        }

        private void BufferCircle(float now)
        {
            if (circleInputFrame == Time.frameCount) return;
            circleInputFrame = Time.frameCount;
            if (!expedition.HasArtery("circle") || expedition.InHub)
            {
                circlePressedAt = curseUntil = -1f;
                return;
            }
            if (circle.WasPressedThisFrame()) circlePressedAt = now;
            if (circlePressedAt < 0f) return;
            bool held = now - circlePressedAt >= 0.3f;
            if (circle.IsPressed() && !held) return;
            heldCircle = held;
            curseUntil = now + settings.specialBuffer;
            circlePressedAt = -1f;
        }

        private void ClearInputs() => strikeUntil = dashUntil = spinUntil = weaponSkillUntil = curseUntil = circlePressedAt = -1f;

        private void ClearCombo()
        {
            nextCombo = State.Idle;
            comboWeapon = null;
        }

        private void ResetAirAttacks()
        {
            airAttackCount = 0;
            airComboConfirmed = airDirectionalUsed = airSpecialUsed = false;
        }

        private void SetGuard(bool active, float now)
        {
            movement.Guarding = active;
            visuals.ShowGuard(active, movement.AimDirection, now < guardFlashUntil);
        }

        private bool TryStartSpecial(float now)
        {
            if (!movement.IsGrounded && airSpecialUsed) return false;

            var weapon = expedition.Equipped;
            int aim = movement.AimDirection;
            bool weaponDash = weaponSkillUntil >= now && weapon.Ability == WeaponAbility.DashStrike &&
                expedition.ProgressFor(weapon).AbilityUnlocked;
            if ((weaponDash || dashUntil >= now) && now >= nextDash &&
                movement.TryStartCombatDash(aim, settings.dashSpeed, settings.dashTravelTime,
                    now + settings.dashTravelDelay))
            {
                damagingDash = weaponDash;
                nextDash = now + settings.dashReuseDelay;
                BeginAttack(State.Dash, Vector2.right * aim, aim, now);
                return true;
            }

            if (weaponSkillUntil >= now && now >= nextHook && movement.IsGrounded &&
                weapon.Ability == WeaponAbility.Hook && expedition.ProgressFor(weapon).AbilityUnlocked &&
                weapon.moveset && weapon.moveset.hook.Duration > 0f)
            {
                nextHook = now + settings.hookReuseDelay;
                BeginAttack(State.Hook, Vector2.right * aim, aim, now);
                return true;
            }

            if (curseUntil >= now && now >= nextBloodCircle && expedition.HasArtery("circle") && !expedition.InHub)
            {
                chargedSpin = heldCircle && HealingCharge > 0;
                if (chargedSpin) HealingCharge--;
                nextBloodCircle = now + settings.spinReuseDelay;
                BeginAttack(State.BloodCircle, Vector2.right * aim, aim, now);
                return true;
            }

            if (spinUntil < now || now < nextSweep || !weapon.moveset || weapon.moveset.circleStrike.Duration <= 0f)
                return false;

            nextSweep = now + settings.spinReuseDelay;
            BeginAttack(State.Spin, Vector2.right * aim, aim, now);
            return true;
        }

        private void BeginAttack(State next, Vector2 aim, int attackFacing, float now)
        {
            movement.CancelAttackStep();
            state = next;
            groundedStrike = movement.IsGrounded;
            bool airborne = !groundedStrike;
            if (airborne)
            {
                if (IsComboAttack)
                    airAttackCount = next == State.Attack3 ? settings.airAttackLimit : airAttackCount + 1;
                else if (IsDirectionalAttack)
                    airDirectionalUsed = true;
                else
                    airSpecialUsed = true;
            }
            movement.SetAttackHeightHold(airborne && settings.holdHeightDuringAirAttacks && next != State.Dash);
            attackWeapon = expedition.Equipped;
            move = SelectMove(attackWeapon, next).WithPhases();
            var progress = expedition.ProgressFor(attackWeapon);
            criticalChance = progress.CriticalChance(attackWeapon);
            criticalMultiplier = progress.CriticalMultiplier();
            executionChance = progress.ExecutionChance(attackWeapon);
            attackLoot = new KillingBlow(attackWeapon, progress.HarvestMultiplier(attackWeapon),
                expedition.Silver, progress.DoubleSilverChance(attackWeapon));
            if (next != State.Dash) damagingDash = false;
            if (next == State.Dash)
            {
                float duration = move.Duration;
                move.startup = settings.dashTravelDelay;
                move.active = settings.dashTravelTime;
                move.recovery = Mathf.Max(2f * Time.fixedDeltaTime, duration - move.ContactEnd);
                move.stepDistance = move.playerRecoil = 0f;
                sampledDash = false;
                if (!damagingDash) move.effect = null;
            }
            else if (next == State.BloodCircle)
            {
                move.effect = null;
                move.stepDistance = 0f;
            }
            else if (next == State.Hook)
            {
                move.effectWidth = settings.hookReach;
                move.effectOffset.x = settings.hookReach * 0.5f;
            }
            direction = aim;
            facing = attackFacing;
            SetGuard(false, now);
            if (move.stepDistance > 0f)
                movement.StartAttackStep(IsGroundLauncher ? Vector2.right * facing : direction, move.stepDistance, move.stepTime);
            strikeDamage = player.Stats.Get(StatsType.AttackDamage) * move.damageScale;
            if (damagingDash) strikeDamage *= progress.DashDamageMultiplier(attackWeapon);
            attackStarted = now;
            sampledActive = playedImpact = gainedHealingCharge = false;
            hitTargets.Clear();
            ClearInputs();
            ClearCombo();
            visuals.ShowStrikeEffect(move, facing, direction, -1f);
            if (next == State.Hook) movement.SetLocomotionBlocked(true);
            if (next == State.Dash && !damagingDash)
                visuals.ShowDash(facing, move, attackWeapon, groundedStrike);
            else if (next == State.BloodCircle) visuals.EndSwing();
            else visuals.Swing(facing, move);
        }

        private static AttackMove SelectMove(WeaponDefinition weapon, State next)
        {
            var moveset = weapon.moveset;
            if (moveset)
            {
                AttackMove configured = next switch
                {
                    State.Attack1 when moveset.combo.Length > 0 => moveset.combo[0],
                    State.Attack2 => moveset.combo[1],
                    State.Attack3 => moveset.finisher,
                    State.Launch => moveset.launcher,
                    State.Slam => moveset.slam,
                    State.Dash => moveset.dashStrike,
                    State.Spin or State.BloodCircle => moveset.circleStrike,
                    State.Hook => moveset.hook,
                    _ => default
                };
                if (configured.Duration > 0f) return configured;
                if (next is State.Launch or State.Slam && moveset.combo.Length > 0) return moveset.combo[0];
            }

            bool isDash = next == State.Dash;
            float startup = isDash ? 0.045f : 0.08f;
            float active = isDash ? 0.185f : 0.08f;
            return new AttackMove
            {
                clip = weapon.attackClip, startup = startup, active = active, clipImpact = startup,
                recovery = isDash ? 0.075f : Mathf.Max(0f, weapon.cooldown - startup - active),
                damageScale = isDash ? 1.15f : 1f, reachScale = 1f, height = 1.8f,
                stepDistance = isDash ? 0f : 0.14f, stepTime = 0.06f,
                enemyKnockback = 0.19f, playerRecoil = 0.04f, hitstop = 0.04f,
                flashDuration = 0.12f, shakeAmplitude = 0.055f, shakeDuration = 0.12f
            };
        }

        private void ResolveHook()
        {
            if (settings.hookMaxTargets <= 0) return;

            Vector2 origin = body.position;
            Vector2 size = new(settings.hookReach, settings.hookHeight);
            Physics2D.OverlapBox(origin + Vector2.right * (facing * size.x * 0.5f), size, 0f, hurtboxFilter, contacts);
            hookTargets.Clear();
            hookCandidates.Clear();
            foreach (var contact in contacts)
            {
                if (!contact) continue;
                var enemy = contact.GetComponentInParent<BloodEnemy>();
                if (!enemy || !enemy.IsAlive || hookTargets.Contains(enemy)) continue;

                Vector2 target = contact.bounds.center;
                float ahead = (target.x - origin.x) * facing;
                if (ahead <= 0f || ahead > size.x || movement.IsAttackObstructed(origin, target)) continue;
                hookTargets.Add(enemy);
                hookCandidates.Add((enemy, ahead));
            }

            if (hookCandidates.Count > settings.hookMaxTargets)
                hookCandidates.Sort((a, b) => a.distance.CompareTo(b.distance));
            int count = Mathf.Min(settings.hookMaxTargets, hookCandidates.Count);
            for (int i = 0; i < count; i++)
                hookCandidates[i].enemy.StartHookPull(origin, facing, settings);
            hookTargets.Clear();
            hookCandidates.Clear();
        }

        private void ResolveDashTravel()
        {
            if (!movement.HasCombatDashTravel) return;
            Vector2 end = movement.CombatDashTravelEnd;
            if (sampledDash && end == lastDashSample) return;

            Vector2 start = sampledDash ? lastDashSample : movement.CombatDashTravelStart;
            ResolveContacts(expedition.InHub, start, end);
            lastDashSample = end;
            sampledDash = true;
        }

        private void ResolveContacts(bool inHub, Vector2 dashStart = default, Vector2 dashEnd = default)
        {
            bool isFinisher = state == State.Attack3;
            bool bloodCircle = state == State.BloodCircle;
            bool pulseAttack = !inHub && (bloodCircle || (isFinisher && expedition.HasArtery("fan")));
            if (pulseAttack && !sampledActive)
            {
                var pulse = new GameObject("Второй пульс").AddComponent<SecondPulse>();
                pulse.Cast(this, expedition, hurtboxFilter, bloodCircle, bloodCircle && chargedSpin,
                    facing, strikeDamage, criticalChance, criticalMultiplier, executionChance, attackLoot);
            }
            if (bloodCircle || (isFinisher && hitTargets.Count > 0)) return;

            float reach = attackWeapon.reach * move.reachScale;
            Vector2 origin = body.position;
            bool groundLauncher = IsGroundLauncher;
            bool isSpin = state == State.Spin;
            bool verticalAim = direction.x == 0f;
            bool verticalHitbox = verticalAim && !groundLauncher;
            Vector2 hitboxDirection = groundLauncher ? Vector2.right * facing : direction;
            Vector2 center = origin + hitboxDirection * (reach - settings.rearTolerance) * 0.5f;
            float regularTop = center.y + move.height * 0.5f;
            float extraHeight = 0f;
            if (IsComboAttack && !verticalAim)
                extraHeight = groundedStrike ? settings.MaxEnemyLaunchHeight :
                    Mathf.Max(settings.MaxEnemyLaunchHeight, settings.airJuggleHeight);
            float feetY = state == State.Launch ? movement.FeetY : 0f;
            center.y += extraHeight * 0.5f;
            Vector2 size = new(reach + settings.rearTolerance, move.height + extraHeight);
            if (state == State.Dash)
            {
                origin = dashStart;
                center = (dashStart + dashEnd) * 0.5f + direction * 0.16f;
                size.x = Mathf.Abs(dashEnd.x - dashStart.x) + 1f;
            }
            if (isSpin)
                Physics2D.OverlapCircle(origin, reach, hurtboxFilter, contacts);
            else
                Physics2D.OverlapBox(center, size, verticalHitbox ? 90f : 0f, hurtboxFilter, contacts);

            IMeleeTarget nearest = null;
            float nearestDistance = float.PositiveInfinity;
            Bounds nearestBounds = default;
            float hitstop = 0f, shake = 0f, recoil = 0f;
            Vector2 recoilDirection = Vector2.zero;
            foreach (var contact in contacts)
            {
                if (contact) ResolveContact(contact.GetComponentInParent<IMeleeTarget>(), contact.bounds);
            }

            if (opponent && opponent.IsAlive)
            {
                Bounds bounds = opponent.HitBounds;
                var rectangle = new Bounds(center, new Vector3(verticalHitbox ? size.y : size.x,
                    verticalHitbox ? size.x : size.y, 20f));
                bool useWeaponEdge = !attackWeapon.moveset && state == State.Attack1 && !verticalAim &&
                    attackWeapon.edgeStart != attackWeapon.edgeEnd &&
                    (extraHeight <= 0f || !((IMeleeTarget)opponent).IsInVerticalKnockback);
                bool touches = isSpin ? bounds.SqrDistance(new Vector3(origin.x, origin.y, bounds.center.z)) <= reach * reach
                    : useWeaponEdge ? attackWeapon.TouchesEdge(origin, facing, bounds) : rectangle.Intersects(bounds);
                if (touches) ResolveContact(opponent, bounds);
            }
            if (nearest != null) Hit(nearest, direction, nearestBounds);
            if (!playedImpact && hitTargets.Count > 0)
            {
                playedImpact = true;
                bool bounced = state == State.Slam && movement.TryPogo(settings.pogoHeight);
                if (!bounced && recoil > 0f)
                    movement.StartAttackStep(recoilDirection, recoil, settings.recoilTime);
                if (cameraShake && shake > 0f) cameraShake.Shake(shake, move.shakeDuration, settings.shakeFrequency);
                StartHitstop(hitstop);
            }

            void ResolveContact(IMeleeTarget target, Bounds bounds)
            {
                if (target == null || !target.IsAlive || hitTargets.Contains(target) ||
                    (inHub && target is not TrainingDummy) || (pulseAttack && target.TargetType != MeleeTargetType.Dummy)) return;
                if (groundLauncher && (target.IsInVerticalKnockback ||
                    Mathf.Abs(bounds.min.y - feetY) > settings.groundLaunchLevelTolerance)) return;
                if (extraHeight > 0f && bounds.min.y > regularTop && !target.IsInVerticalKnockback) return;

                Vector2 targetCenter = bounds.center;
                if (movement.IsAttackObstructed(origin, targetCenter)) return;
                Vector2 offset = targetCenter - origin;
                if (!isFinisher)
                {
                    Vector2 hitDirection = isSpin && offset != Vector2.zero ? offset.normalized : direction;
                    Hit(target, hitDirection, bounds);
                    return;
                }

                float distance = offset.sqrMagnitude;
                if (distance >= nearestDistance) return;
                nearest = target;
                nearestDistance = distance;
                nearestBounds = bounds;
            }

            void Hit(IMeleeTarget target, Vector2 hitDirection, Bounds bounds)
            {
                hitTargets.Add(target);
                ImpactProfile profile = settings.ImpactFor(target.TargetType);
                bool airComboContact = !groundedStrike && IsComboAttack && target.IsAirborne;
                VerticalKnockback verticalKnockback = default;
                if (state == State.Launch)
                    verticalKnockback = VerticalKnockback.FromLaunch(bounds.min.y - feetY, profile.knockback, settings);
                else if (state == State.Slam)
                    verticalKnockback = VerticalKnockback.FromSlam(profile.knockback, settings);
                else if (airComboContact && settings.airJuggleHeight > 0f && profile.knockback > 0f)
                {
                    float roomAboveTarget = origin.y + settings.airJuggleHeight - bounds.center.y;
                    float rise = Mathf.Clamp(roomAboveTarget, 0f, settings.airJuggleHeight * profile.knockback);
                    verticalKnockback = VerticalKnockback.FromAirCombo(rise, settings);
                }
                bool critical = criticalChance > 0f && (criticalChance >= 1f || Random.value < criticalChance);
                float damage = critical ? strikeDamage * criticalMultiplier : strikeDamage;
                float executableHealth = target.ExecutableHealth;
                bool executed = damage > 0f && executableHealth > 0f && executionChance > 0f &&
                    Random.value < executionChance;
                if (executed) damage = Mathf.Max(damage, executableHealth);

                Color flashColor = executed ? new Color(1f, 0.26f, 0.42f) :
                    critical ? new Color(1f, 0.49f, 0.19f) : settings.enemyFlashColor;
                target.Hit(new MeleeHit(damage, hitDirection, attackLoot, move.enemyKnockback * profile.knockback,
                    move.flashDuration, profile.flash, flashColor, verticalKnockback));
                if (airComboContact && airAttackCount == 1 && !movement.IsGrounded && strikeDamage > 0f)
                    airComboConfirmed = true;

                if (!gainedHealingCharge && strikeDamage > 0f && target.TargetType != MeleeTargetType.Dummy)
                {
                    HealingCharge = Mathf.Min(HealingCharge + 1, MaxHealingCharge);
                    gainedHealingCharge = true;
                }
                hitstop = Mathf.Max(hitstop, move.hitstop * profile.hitstop);
                shake = Mathf.Max(shake, move.shakeAmplitude * profile.shake);
                float candidate = move.playerRecoil * profile.recoil;
                if (candidate <= recoil) return;
                recoil = candidate;
                recoilDirection = -hitDirection;
            }
        }

        private void StartHitstop(float duration)
        {
            if (duration <= 0f || Time.timeScale <= 0f) return;
            timeBeforeHitstop = Time.timeScale;
            hitstopUntil = Time.unscaledTime + duration;
            hitstopActive = true;
            Time.timeScale = 0f;
        }

        internal void HoldForCinematic()
        {
            StopAttack();
            ClearInputs();
            ClearCombo();
            SetGuard(false, Time.time);
            IsHealing = false;
            movement.HoldForCinematic();
        }

        internal void EndHitstop()
        {
            if (!hitstopActive) return;
            Time.timeScale = timeBeforeHitstop;
            hitstopActive = false;
        }

        private void ClearImpact()
        {
            EndHitstop();
            if (cameraShake) cameraShake.Clear();
        }

        private void StopAttack()
        {
            if (state == State.Dash) movement.CancelCombatDash();
            if (state == State.Hook) movement.SetLocomotionBlocked(false);
            state = State.Idle;
            movement.SetAttackHeightHold(false);
            movement.CancelAttackStep();
            hitTargets.Clear();
            visuals.ShowStrikeEffect(default, facing, direction, -1f);
            visuals.EndSwing();
        }

        public void RestoreHealth()
        {
            IsHealing = false;
            Health = MaxHealth;
        }

        public void TakeHit(float damage) => ReceiveAttack(damage, body.position);

        public HitOutcome ReceiveAttack(float damage, Vector2 source, float stunDuration = 0f, bool bypassGuard = false)
        {
            if (damage <= 0f || Defeated || expedition.InHub || Time.time < invulnerableUntil) return HitOutcome.Ignored;
            if (!bypassGuard && TryBlock(source)) return HitOutcome.Blocked;

            ApplyDamage(damage, true, stunDuration);
            return HitOutcome.Landed;
        }

        internal float ReceiveBelfryScream(float damage, Vector2 source)
        {
            if (Defeated || expedition.InHub || TryBlock(source)) return 0f;
            float before = Health;
            ApplyDamage(damage, false, 0f);
            return before - Health;
        }

        private bool TryBlock(Vector2 source)
        {
            float relativeX = source.x - body.position.x;
            if (!IsGuarding || relativeX * movement.AimDirection < -settings.guardRearTolerance) return false;
            guardFlashUntil = Time.time + settings.guardFlashTime;
            SetGuard(true, Time.time);
            return true;
        }

        internal void ReceiveBlast(float damage, Vector2 source, float push)
        {
            if (Defeated || expedition.InHub) return;

            const float pushDuration = 0.24f;
            ReceiveAttack(damage, source, pushDuration);
            movement.StartKnockback(push, pushDuration);
        }

        public void DrainHealth(float damage)
        {
            if (damage > 0f && !Defeated && !expedition.InHub) ApplyDamage(damage, false, 0f);
        }

        private void ApplyDamage(float damage, bool grantsInvulnerability, float stunDuration)
        {
            Health = Mathf.Max(0f, Health - damage);
            InkFx.HeroHurt(body.position + Vector2.up * 0.1f, new Vector2(Random.Range(-1f, 1f), 0.6f), Defeated);
            IsHealing = false;
            float now = Time.time;
            if (grantsInvulnerability) invulnerableUntil = now + settings.invulnerability;

            bool staggered = stunDuration > 0f;
            if (staggered) stunnedUntil = Mathf.Max(stunnedUntil, now + stunDuration);
            if (staggered || Defeated)
            {
                StopAttack();
                ClearInputs();
                ClearCombo();
                ClearImpact();
                SetGuard(false, now);
                movement.CancelCombatDash();
            }
            visuals.Hit(Defeated, staggered);
            if (Defeated)
            {
                CancelPulses();
                HealingCharge = 0;
                movement.SetLocomotionBlocked(true);
                body.linearVelocity = new Vector2(0f, Mathf.Min(0f, body.linearVelocity.y));
            }
        }

        internal void GainPulseCharge() => HealingCharge = Mathf.Min(HealingCharge + 1, MaxHealingCharge);

        private void CancelPulses()
        {
            foreach (var pulse in GetComponentsInChildren<SecondPulse>())
            {
                pulse.gameObject.SetActive(false);
                Destroy(pulse.gameObject);
            }
        }

        public void BeginEncounter(Vector2 position)
        {
            CancelPulses();
            ResetAirAttacks();
            HealingCharge = 0;
            nextHealAllowed = 0f;
            movement.ResetCombatDash();
            movement.ResetKnockback();
            movement.ResetJump();
            body.position = position;
            body.linearVelocity = Vector2.zero;
            RestoreHealth();
            StopAttack();
            ClearInputs();
            ClearCombo();
            ClearImpact();
            nextDash = nextSweep = nextBloodCircle = nextHook = invulnerableUntil = guardFlashUntil = stunnedUntil = 0f;
            SetGuard(false, Time.time);
            movement.SetLocomotionBlocked(false);
            movement.enabled = true;
            visuals.ResetPose();
        }
    }
}
