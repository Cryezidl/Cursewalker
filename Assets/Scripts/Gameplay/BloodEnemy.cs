using TCT.Core;
using UnityEngine;

namespace TCT.Gameplay
{
    public sealed class BloodEnemy : MonoBehaviour, IMeleeTarget
    {
        public enum Species { Claw, Fox, Calyptra, AshRat, SmolderingVillager }
        internal const float VillageRatAcquireRange = 15.5f;
        private const float BlastFuse = 1f;
        private const float BlastFlashTime = 0.18f;
        private static readonly Color VillagerTint = new(0.94f, 0.64f, 0.39f);
        private static readonly Color BlastColor = new(1f, 0.40f, 0.12f);
        private enum State { Roam, Windup, Active, Recover, Latched, Stagger, HookPull, HookStun, Primed, Dead }
        private enum Move { Claw, Shear, Bite, Pounce, Siphon }

        [SerializeField] private Species species;
        [SerializeField] private SpriteRenderer art, cue, pickup;
        [SerializeField] private Collider2D hurtbox;
        [SerializeField] private Sprite[] poses;
        [SerializeField] private Sprite placeholder;
        [SerializeField] private LootTable loot;
        [SerializeField] private LayerMask terrain;
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0.1f)] private float speed = 2.4f;
        [SerializeField, Min(0f)] private float playerStunDuration;
        [SerializeField, Min(0.1f)] private float blastRadius = 2.6f;
        [SerializeField, Min(0f)] private float blastEnemyDamage = 60f;
        [SerializeField, Min(0f)] private float blastHeroDamage = 20f;
        [SerializeField, Min(0f)] private float blastKnockback = 1.6f;

        private static readonly Color Telegraph = new(1f, 0.68f, 0.53f);
        private Color flashColor;
        private float flashStrength;
        private ArenaFighter hero;
        private DemoExpedition expedition;
        private VillageEnemySpawner village;
        private BelfryBoss belfryBoss;
        private float formationOffset;
        private Rigidbody2D heroBody;
        private Vector2 home, aim, attackOrigin, pickupPosition, hookDestination;
        private Vector3 artOrigin, artScale;
        private ResourceWallet drops;
        private LineRenderer blastRing;
        private KillingBlow blastTriggerLoot;
        private float detonateAt, blastVisibleUntil;
        private State state;
        private VerticalKnockback verticalKnockback;
        private Move move;
        private float since, nextAttack, nextDrain, flashUntil, regroupUntil;
        private float health, patrolCenterX, hookPullSpeed, hookStunDuration;
        private int hookDirection;
        private bool hookFollowsGround;
        private float villageMin = float.NegativeInfinity, villageMax = float.PositiveInfinity;
        private int facing = 1, lockedFacing, patrolDirection = 1, attacks, claws;
        private bool touched, pursuing;

        bool IMeleeTarget.IsInVerticalKnockback => verticalKnockback.IsActive;
        bool IMeleeTarget.IsAirborne => verticalKnockback.IsActive || Flying ||
            !TryFindGround(Position.x, out var floor) || Position.y > floor.y + 0.06f;

        MeleeTargetType IMeleeTarget.TargetType => species switch
        {
            Species.Fox or Species.AshRat => MeleeTargetType.Fox,
            Species.Calyptra => MeleeTargetType.Calyptra,
            _ => MeleeTargetType.Claw
        };

        public bool IsAlive => state != State.Dead && health > 0;
        public float Health => health;
        float IMeleeTarget.ExecutableHealth =>
            state != State.Primed && health < maxHealth * WeaponProgression.ExecutionHealthThreshold ? health : 0f;
        internal bool HasPendingDeathEffects => drops != null || Time.time < blastVisibleUntil;

        internal bool IsRat => species == Species.AshRat;
        private bool IsVillager => species == Species.SmolderingVillager;
        internal bool IsFlying => Flying;
        internal bool IsAttacking => state is State.Windup or State.Active or State.Latched;
        internal bool IsEngaged => pursuing || IsAttacking || state == State.Primed;

        internal void JoinVillage(VillageEnemySpawner spawner, float start, float end, float attackDelay)
        {
            village = spawner;
            (villageMin, villageMax) = (start, end);
            formationOffset = Random.Range(0f, 0.65f);
            nextAttack = Time.time + attackDelay;
        }

        internal SpriteRenderer BeginBelfryDissolve()
        {
            enabled = false;
            hurtbox.enabled = false;
            cue.enabled = false;
            pickup.enabled = false;
            if (blastRing) blastRing.enabled = false;
            SetState(State.Dead);
            health = 0f;
            drops = null;
            return art;
        }

        internal void JoinBelfry(BelfryBoss boss, float start, float end, float attackDelay)
        {
            belfryBoss = boss;
            (villageMin, villageMax) = (start, end);
            nextAttack = Time.time + attackDelay;
        }

        private bool Flying => species == Species.Calyptra;
        private Vector2 Position => transform.position;
        private Vector2 HeroPosition => heroBody.position;

        private void Awake()
        {
            home = transform.position;
            artOrigin = art.transform.localPosition;
            artScale = art.transform.localScale;
            hero = FindFirstObjectByType<ArenaFighter>();
            if (hero)
            {
                expedition = hero.GetComponent<DemoExpedition>();
                heroBody = hero.GetComponent<Rigidbody2D>();
            }
            ResetEncounter();
        }

        public void ResetEncounter()
        {
            transform.position = home;
            verticalKnockback = default;
            patrolCenterX = home.x;
            health = maxHealth;
            attacks = claws = 0;
            touched = pursuing = false;
            flashUntil = regroupUntil = 0f;
            drops = null;
            blastTriggerLoot = default;
            detonateAt = blastVisibleUntil = 0f;
            if (blastRing) blastRing.enabled = false;
            nextAttack = Time.time + 0.35f;
            art.enabled = hurtbox.enabled = true;
            cue.enabled = pickup.enabled = false;
            SetState(State.Roam);
            RenderPose();
        }

        private void Update()
        {
            if (!hero || expedition.MenuBlocksGameplay || Time.timeScale <= 0f ||
                (village && expedition.BelfryFightActive)) return;
            if (state == State.Primed)
            {
                if (verticalKnockback.IsActive) AdvanceVerticalKnockback();
                UpdateBlastFuse();
                return;
            }
            if (state == State.Dead)
            {
                UpdateBlastFlash();
                art.enabled = Time.time < flashUntil;
                UpdateLoot();
                if (belfryBoss && !art.enabled) Destroy(gameObject);
                return;
            }
            if (verticalKnockback.IsActive)
            {
                AdvanceVerticalKnockback();
                if (!verticalKnockback.IsActive && state != State.HookStun) SetState(State.Roam);
                RenderPose();
                return;
            }
            if (hero.Defeated || expedition.InHub || (village && !village.CanPursueAt(HeroPosition.x)))
            {
                Disengage();
                RenderPose();
                return;
            }

            float elapsed = Time.time - since;
            switch (state)
            {
                case State.Roam: Roam(); break;
                case State.Windup:
                    if (elapsed >= WindupTime()) CommitAttack();
                    else if (Flying) MoveToward(attackOrigin + new Vector2(lockedFacing * 0.25f, 0.19f), speed * 0.47f, false);
                    break;
                case State.Active: AdvanceAttack(elapsed); break;
                case State.Latched: Drain(elapsed); break;
                case State.Recover:
                    Recover(elapsed);
                    break;
                case State.HookPull:
                    AdvanceHookPull();
                    break;
                case State.HookStun:
                    if (elapsed >= hookStunDuration) SetState(State.Roam);
                    break;
                case State.Stagger:
                    if (!Flying && TryFindGround(Position.x, out var floor) && Position.y > floor.y)
                        MoveToward(floor, 9f, false);
                    if (elapsed >= 0.14f) SetState(State.Roam);
                    break;
            }
            RenderPose();
        }

        internal void StartHookPull(Vector2 origin, int direction, CombatSettings settings)
        {
            if (!IsAlive || state == State.Primed) return;

            float destinationX = ClampToVillage(direction > 0
                ? Mathf.Min(Position.x, origin.x + settings.hookStopDistance)
                : Mathf.Max(Position.x, origin.x - settings.hookStopDistance));
            hookDestination = new Vector2(destinationX, origin.y);
            hookFollowsGround = !Flying && TryFindGround(Position.x, out var currentFloor) &&
                Position.y <= currentFloor.y + 0.06f;
            if (!Flying && TryFindGround(destinationX, out var floor)) hookDestination.y = floor.y;
            hookDirection = direction;
            hookPullSpeed = Mathf.Max(0.1f, settings.hookPullSpeed);
            hookStunDuration = Mathf.Max(0.01f, settings.hookStunDuration);
            verticalKnockback = default;
            cue.enabled = false;
            facing = -direction;
            SetState(State.HookPull);
        }

        private void AdvanceHookPull()
        {
            if (!MoveToward(hookDestination, hookPullSpeed, hookFollowsGround))
            {
                nextAttack = Mathf.Max(nextAttack, Time.time + 0.14f);
                SetState(State.Stagger);
                return;
            }

            Vector2 remaining = hookDestination - Position;
            if (hookFollowsGround) remaining.y = 0f;
            if (remaining.sqrMagnitude > 0.0025f) return;

            nextAttack = Mathf.Max(nextAttack, Time.time + hookStunDuration);
            SetState(State.HookStun);
        }

        private void Roam()
        {
            Vector2 toHero = HeroPosition - Position;
            float acquireRange = Flying ? 8.4f : 9.5f;
            if (village) acquireRange = IsRat ? VillageRatAcquireRange : 17f;
            float alertRange = pursuing ? acquireRange + 2f : acquireRange;
            if (Mathf.Abs(toHero.x) > alertRange || Mathf.Abs(toHero.y) > (Flying ? 6f : 3.4f))
            {
                Disengage();
                return;
            }

            pursuing = true;
            facing = toHero.x < 0f ? -1 : 1;
            float horizontal = Mathf.Abs(toHero.x);
            bool canAttack = (IsRat || !village || village.HasLargeAttackSlot()) &&
                (!belfryBoss || !belfryBoss.SummonsHoldAttacks);
            if (canAttack && Time.time >= nextAttack && SelectAttack(horizontal, toHero.y) &&
                Clear(Position + Vector2.up * 0.38f, HeroPosition))
            {
                lockedFacing = facing;
                attackOrigin = Position;
                if (TryPlanAttack())
                {
                    SetState(State.Windup);
                    return;
                }
            }

            float desiredGap = species switch
            {
                Species.AshRat => 0.7f + formationOffset,
                Species.Calyptra => 1.65f,
                Species.Fox => 0.93f,
                _ => 1.04f
            };
            if (!canAttack) desiredGap = 2.8f + formationOffset;
            Vector2 goal = new(ClampToVillage(HeroPosition.x - facing * desiredGap),
                Flying ? Mathf.Clamp(HeroPosition.y + 1.32f, home.y - 0.5f, home.y + 1.6f) : home.y);
            bool beyondVillage = Mathf.Abs(HeroPosition.x - ClampToVillage(HeroPosition.x)) >
                (Flying ? 0.60f : 1.4f);
            if (beyondVillage && Mathf.Abs(Position.x - goal.x) < 0.12f && Time.time >= regroupUntil)
                regroupUntil = Time.time + 0.65f;
            if (beyondVillage && Time.time < regroupUntil)
                goal.x = ClampToVillage(goal.x - facing * 1.2f);

            if (!MoveToward(goal, speed, !Flying) && Flying)
            {
                float clearance = Mathf.Min(Position.y + 0.9f, home.y + 2.4f);
                MoveToward(new Vector2(Position.x, clearance), speed, false);
            }
        }

        private float ClampToVillage(float x) => Mathf.Clamp(x, villageMin, villageMax);

        private bool TryPlanAttack()
        {
            aim = HeroPosition;
            if (move == Move.Pounce)
            {
                float landingX = ClampToVillage(aim.x + lockedFacing * 0.32f);
                if (!TryFindGround(landingX, out var landing)) return false;
                if ((landing.x - Position.x) * lockedFacing < (IsRat ? 0.16f : 1f) || Mathf.Abs(landing.x - aim.x) > 0.9f)
                    return false;
                aim = landing;
                Vector2 previous = Position;
                for (int step = 1; step <= 6; step++)
                {
                    Vector2 next = PouncePosition(step / 6f);
                    if (!Clear(previous + Vector2.up * 0.29f, next + Vector2.up * 0.29f)) return false;
                    previous = next;
                }
            }
            else if (move == Move.Siphon)
            {
                Vector2 chest = aim + Vector2.up * 0.23f;
                aim = new Vector2(ClampToVillage(chest.x + lockedFacing * 0.25f), chest.y);
                return Mathf.Abs(chest.x - aim.x) <= 0.48f &&
                    (aim - Position).sqrMagnitude >= 0.2f && Clear(Position, aim);
            }

            return true;
        }

        private Vector2 PouncePosition(float progress) => Vector2.Lerp(attackOrigin, aim, progress) +
            Vector2.up * ((IsRat ? 0.63f : 1.24f) * 4f * progress * (1f - progress));

        private bool SelectAttack(float horizontal, float vertical)
        {
            if (Flying)
            {
                move = Move.Siphon;
                return horizontal <= 3.65f && Mathf.Abs(vertical) <= 3.1f;
            }
            if (Mathf.Abs(HeroPosition.y - (Position.y + 0.46f)) > 1.20f) return false;
            if (IsRat)
            {
                move = Move.Pounce;
                return horizontal <= 2.6f;
            }
            if (species == Species.Fox)
            {
                move = horizontal <= 1.45f ? Move.Bite : Move.Pounce;
                return horizontal <= 4.65f;
            }

            bool doubleClaw = !IsVillager && (horizontal > 1.45f || attacks % 3 == 2 || hero.IsGuarding);
            move = doubleClaw ? Move.Shear : Move.Claw;
            return horizontal <= (doubleClaw ? 2.35f : 1.55f);
        }

        private void Patrol()
        {
            float goalX = ClampToVillage(patrolCenterX + patrolDirection * 2.6f);
            if (Mathf.Abs(Position.x - goalX) < 0.09f)
            {
                patrolDirection = -patrolDirection;
                goalX = ClampToVillage(patrolCenterX + patrolDirection * 2.6f);
            }
            facing = patrolDirection;
            Vector2 goal = new(goalX, home.y + (Flying ? Mathf.Sin(Time.time * 2.1f) * 0.25f : 0f));
            if (!MoveToward(goal, speed * 0.38f, !Flying)) patrolDirection = -patrolDirection;
        }

        private void Disengage()
        {
            if (pursuing || state != State.Roam) patrolCenterX = village ? home.x : Position.x;
            pursuing = false;
            if (state != State.Roam) SetState(State.Roam);
            Patrol();
        }

        private void CommitAttack()
        {
            attackOrigin = Position;
            if (move == Move.Siphon && ((aim - Position).sqrMagnitude < 0.13f || !Clear(Position, aim)))
            {
                SetState(State.Roam);
                nextAttack = Time.time + 0.18f;
                return;
            }
            touched = false;
            SetState(State.Active);
        }

        private void AdvanceAttack(float elapsed)
        {
            float duration = ActiveTime();
            float t = Mathf.Clamp01(elapsed / duration);
            if (move == Move.Pounce)
            {
                Vector2 next = PouncePosition(t);
                if (!TryMove(next, false)) { FinishAttack(); return; }
            }
            else if (move == Move.Siphon)
            {
                if (!TryMove(Vector2.Lerp(attackOrigin, aim, t), false)) { FinishAttack(); return; }
            }

            if (!touched)
            {
                if (move == Move.Siphon) TryLatch();
                else if (t >= (move == Move.Pounce ? 0.24f : 0.0f)) TryStrike();
            }
            if (state == State.Active && elapsed >= duration) FinishAttack();
        }

        private void TryStrike()
        {
            float reach = move switch { Move.Shear => 2.40f, Move.Pounce => 1.08f, Move.Bite => 1.43f, _ => 1.55f };
            float damage = move switch { Move.Shear => 22f, Move.Pounce => 18f, Move.Bite => 12f, _ => 11f };
            if (IsRat)
            {
                reach = 0.73f;
                damage = 6f;
            }
            Vector2 origin = Position + Vector2.up * (IsRat ? 0.30f : 0.52f);
            Vector2 delta = HeroPosition - origin;
            float ahead = delta.x * lockedFacing;
            if (ahead < (move == Move.Pounce ? -0.37f : -0.13f) || ahead > reach ||
                Mathf.Abs(delta.y) > 0.82f || !Clear(origin, HeroPosition)) return;

            touched = true;
            hero.ReceiveAttack(damage, Position, playerStunDuration);
        }

        private void TryLatch()
        {
            Vector2 chest = HeroPosition + Vector2.up * 0.23f;
            if (Vector2.Distance(Position, chest) > 0.72f || !Clear(Position, chest)) return;

            touched = true;
            if (hero.ReceiveAttack(2f, Position, playerStunDuration) != HitOutcome.Landed)
            {
                FinishAttack();
                return;
            }
            SetState(State.Latched);
            nextDrain = Time.time + 0.38f;
        }

        private void Drain(float elapsed)
        {
            Vector2 attachment = HeroPosition + new Vector2(-lockedFacing * 0.53f, 0.31f);
            attachment.x = ClampToVillage(attachment.x);
            transform.position = attachment;
            if (elapsed >= 1.81f) { FinishAttack(); return; }
            if (Time.time < nextDrain) return;

            nextDrain = Time.time + 0.41f;
            hero.DrainHealth(3f);
            health = Mathf.Min(maxHealth, health + 3f);
        }

        private void FinishAttack()
        {
            if (move == Move.Claw) claws++;
            attacks++;
            if (move == Move.Pounce) TryMove(new Vector2(Position.x, home.y), true);
            nextAttack = Time.time + RecoveryTime() + (IsRat ? 0.45f + formationOffset : Flying ? 0.47f : 0.06f);
            SetState(State.Recover);
        }

        private void Recover(float elapsed)
        {
            if (elapsed >= RecoveryTime())
            {
                SetState(State.Roam);
                return;
            }

            // Give the player an opening after a dodge instead of turning into a second attack immediately.
            if (Flying)
                MoveToward(aim + new Vector2(-lockedFacing * 1.15f, 0.91f), speed * 0.72f, false);
            else if (elapsed < 0.24f && (move == Move.Shear || move == Move.Bite))
                MoveToward(attackOrigin - Vector2.right * lockedFacing * 0.45f, speed * 0.70f, true);
        }

        void IMeleeTarget.Hit(MeleeHit hit) => ApplyHit(hit, false);

        private void ApplyHit(MeleeHit hit, bool fromBlast)
        {
            if (hit.Damage <= 0f || !IsAlive || (fromBlast && state == State.Primed)) return;
            health = Mathf.Max(0f, health - hit.Damage);
            InkFx.EnemyHit(art.bounds.center, hit.Direction, health <= 0f);
            flashUntil = Time.time + hit.FlashDuration;
            flashColor = hit.FlashColor;
            flashStrength = hit.FlashStrength;
            if (hit.FlashDuration > 0f) art.color = Color.Lerp(Color.white, flashColor, flashStrength);
            cue.enabled = false;
            if (health <= 0f)
            {
                if (IsVillager && state != State.Primed) PrimeBlast(hit.Loot);
                else Die(hit.Loot);
                return;
            }

            if (state is State.HookPull or State.Primed) return;

            bool stagger = state is not (State.Stagger or State.HookStun);
            if (stagger)
            {
                nextAttack = Mathf.Max(nextAttack, Time.time + 0.14f);
                SetState(State.Stagger);
            }
            if (hit.VerticalKnockback.IsActive)
            {
                verticalKnockback = hit.VerticalKnockback;
                return;
            }
            if (hit.Knockback <= 0f) return;

            Vector2 push = verticalKnockback.IsActive ? Vector2.right * hit.Direction.x : hit.Direction;
            bool grounded = push.y <= 0f && !verticalKnockback.IsActive && !Flying &&
                TryFindGround(Position.x, out var groundAtHit) && Position.y <= groundAtHit.y + 0.06f;
            TryMove(Position + push * hit.Knockback, grounded);
        }

        private void Die(KillingBlow killingBlow)
        {
            health = 0f;
            SetState(State.Dead);
            hurtbox.enabled = false;
            blastTriggerLoot = default;
            if (blastRing) blastRing.enabled = false;
            drops = loot && !belfryBoss ? loot.Resolve(killingBlow) : null;
            if (drops == null) return;
            if (village) expedition.RecordBelfryHarvest(killingBlow, drops);

            var ground = Physics2D.Raycast(Position + Vector2.up * 0.2f, Vector2.down, 10f, terrain);
            pickupPosition = new Vector2(Position.x, (ground ? ground.point.y : home.y) + 0.25f);
            pickup.enabled = true;
        }

        private void PrimeBlast(KillingBlow killingBlow)
        {
            health = 1f;
            SetState(State.Primed);
            blastTriggerLoot = killingBlow;
            detonateAt = Time.time + BlastFuse;
            if (!blastRing)
            {
                var warning = new GameObject("Blast radius");
                warning.transform.SetParent(transform, false);
                blastRing = warning.AddComponent<LineRenderer>();
                blastRing.sharedMaterial = pickup.sharedMaterial;
                blastRing.useWorldSpace = false;
                blastRing.loop = true;
                blastRing.sortingLayerID = art.sortingLayerID;
                blastRing.sortingOrder = art.sortingOrder + 1;
                blastRing.positionCount = 40;
                for (int i = 0; i < blastRing.positionCount; i++)
                {
                    float angle = 2f * Mathf.PI * i / blastRing.positionCount;
                    blastRing.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * blastRadius);
                }
                InkDangerRing.Attach(blastRing, blastRadius);
            }
            blastRing.transform.position = hurtbox.transform.TransformPoint(hurtbox.offset);
            SetBlastRing(0.05f, 0.28f);
            blastRing.enabled = true;
        }

        private void UpdateBlastFuse()
        {
            float remaining = detonateAt - Time.time;
            if (remaining > 0f)
            {
                float heat = 1f - remaining / BlastFuse;
                art.color = Color.Lerp(VillagerTint, BlastColor, heat);
                SetBlastRing(0.05f, 0.28f + heat * 0.45f);
                return;
            }

            Die(blastTriggerLoot);
            blastVisibleUntil = Time.time + BlastFlashTime;
            SetBlastRing(0.22f, 1f);
            blastRing.enabled = true;
            Explode();
        }

        private void UpdateBlastFlash()
        {
            if (!blastRing || !blastRing.enabled) return;
            float brightness = Mathf.Clamp01((blastVisibleUntil - Time.time) / BlastFlashTime);
            SetBlastRing(0.22f, brightness);
            blastRing.enabled = brightness > 0f;
        }

        private void SetBlastRing(float width, float opacity)
        {
            Color color = BlastColor;
            color.a = opacity;
            blastRing.startColor = blastRing.endColor = color;
            blastRing.startWidth = blastRing.endWidth = width;
        }

        private void Explode()
        {
            Vector2 center = blastRing.transform.position;
            Vector2 toHero = HeroPosition - center;
            if (toHero.sqrMagnitude <= blastRadius * blastRadius)
                hero.ReceiveBlast(blastHeroDamage, center, BlastPush(toHero));

            Physics2D.SyncTransforms();
            var hit = new MeleeHit(blastEnemyDamage, Vector2.zero, default, 0f, 0.15f, 0.85f, BlastColor, default);
            foreach (var contact in Physics2D.OverlapCircleAll(center, blastRadius, 1 << hurtbox.gameObject.layer))
            {
                if (!contact.TryGetComponent<BloodEnemy>(out var enemy) || contact != enemy.hurtbox || !enemy.IsAlive)
                    continue;

                enemy.PushFromBlast(BlastPush((Vector2)contact.bounds.center - center));
                enemy.ApplyHit(hit, true);
            }
        }

        private float BlastPush(Vector2 offset) =>
            Mathf.Sign(offset.x) * blastKnockback * Mathf.Lerp(1f, 0.45f, offset.magnitude / blastRadius);

        private void PushFromBlast(float distance)
        {
            bool grounded = !Flying && !verticalKnockback.IsActive &&
                TryFindGround(Position.x, out var floor) && Position.y <= floor.y + 0.06f;
            // Stop at terrain and leave lethal drops at the displaced position.
            int steps = Mathf.CeilToInt(Mathf.Abs(distance) / 0.18f);
            for (int i = 0; i < steps; i++)
                if (!TryMove(Position + Vector2.right * (distance / steps), grounded)) break;
        }

        private void AdvanceVerticalKnockback()
        {
            Vector3 position = transform.position;
            Vector2 feet = (Vector2)position + Vector2.up * 0.1f;
            float top = Mathf.Max(position.y, hurtbox.bounds.max.y);
            var ground = Physics2D.Raycast(feet, Vector2.down, 24f, terrain);
            var overhead = Physics2D.Raycast(new Vector2(position.x, top), Vector2.up, 4f, terrain);
            float floor = ground && ground.normal.y > 0.55f ? ground.point.y + 0.02f : Mathf.Min(position.y, home.y);
            float ceiling = overhead && overhead.normal.y < -0.55f
                ? position.y + overhead.distance - 0.02f
                : float.PositiveInfinity;
            position.y = verticalKnockback.Advance(position.y, floor, ceiling, Time.deltaTime);
            transform.position = position;
        }

        private void UpdateLoot()
        {
            if (!pickup.enabled || drops == null) return;
            pickup.transform.position = pickupPosition + Vector2.up * (0.055f * Mathf.Sin(Time.time * 6f));
            if (hero.Defeated || (HeroPosition - (Vector2)pickup.transform.position).sqrMagnitude > 0.68f) return;
            foreach (var item in drops.Entries) expedition.Collect(item.Key, item.Value);
            drops = null;
            pickup.enabled = false;
        }

        private bool MoveToward(Vector2 goal, float rate, bool grounded)
        {
            if (grounded) goal.y = Position.y;
            Vector2 target = Vector2.MoveTowards(Position, goal, rate * Time.deltaTime);
            return TryMove(target, grounded);
        }

        private bool TryMove(Vector2 target, bool grounded)
        {
            target.x = ClampToVillage(target.x);
            Vector2 offset = Flying ? Vector2.zero : Vector2.up * 0.29f;
            Vector2 start = Position + offset;
            if (grounded)
            {
                if (!TryFindGround(target.x, out target) || target.y > Position.y + 0.86f) return false;
                start.y = Mathf.Max(Position.y, target.y) + offset.y;
            }
            Vector2 end = target + offset;
            if (grounded) end.y = start.y;
            if (!Clear(start, end)) return false;
            transform.position = target;
            return true;
        }

        private bool TryFindGround(float x, out Vector2 position)
        {
            var floor = Physics2D.Raycast(new Vector2(x, home.y + 1.35f), Vector2.down, 2.7f, terrain);
            position = floor.point + Vector2.up * 0.02f;
            return floor && floor.normal.y >= 0.55f;
        }

        private bool Clear(Vector2 start, Vector2 end) => !Physics2D.Linecast(start, end, terrain);

        private void SetState(State next)
        {
            state = next;
            since = Time.time;
        }

        private float WindupTime() => move switch
        { Move.Shear => 0.43f, Move.Pounce => IsRat ? 0.28f : 0.32f, Move.Siphon => 0.30f, Move.Bite => 0.24f, _ => 0.27f };

        private float ActiveTime() => move switch
        { Move.Pounce => IsRat ? 0.29f : 0.39f, Move.Siphon => 0.36f, Move.Shear => 0.16f, _ => 0.12f };

        private float RecoveryTime() => move switch
        { Move.Shear => 0.40f, Move.Pounce => 0.29f, Move.Siphon => 0.33f, _ => 0.22f };

        private void RenderPose()
        {
            float elapsed = Time.time - since;
            bool committing = state is State.Windup or State.Active or State.Latched;
            float beat = Time.time * (Flying ? 8.5f : 4.2f);
            int pose = 0;
            if (Flying) pose = state == State.Latched ? 3 : committing ? 2 : (int)(beat) % 2;
            else if (state == State.Active) pose = move switch
            {
                Move.Shear or Move.Pounce => 3,
                Move.Claw => 1 + (claws % 2),
                _ => 1
            };
            else if (state == State.Windup && move == Move.Pounce) pose = 2;

            if (placeholder) art.sprite = placeholder;
            else if (pose < poses.Length && poses[pose]) art.sprite = poses[pose];
            int look = committing ? lockedFacing : facing;
            art.flipX = look < 0;
            Color poseColor = state == State.Windup
                ? Color.Lerp(Color.white, Telegraph, 0.45f + 0.55f * Mathf.Clamp01(elapsed / WindupTime()))
                : state == State.Active ? new Color(1f, 0.55f, 0.49f)
                : state == State.HookStun ? new Color(0.83f, 0.76f, 1f) : Color.white;
            if (IsRat) poseColor *= new Color(0.82f, 0.79f, 0.91f);
            if (IsVillager) poseColor *= VillagerTint;
            art.color = Time.time < flashUntil ? Color.Lerp(poseColor, flashColor, flashStrength) : poseColor;
            if (placeholder)
            {
                Vector2 stretch = state == State.Windup ? new Vector2(0.9f, 0.83f) :
                    state == State.Active ? new Vector2(1.13f, 1.03f) : Vector2.one;
                art.transform.localScale = Vector3.Scale(artScale, new Vector3(stretch.x, stretch.y, 1f));
            }
            float bob = committing ? 0f : Mathf.Sin(beat) * (Flying ? 0.10f : 0.038f);
            float lean = state == State.Windup && !Flying ? look * 7f :
                state == State.Active && move == Move.Bite ? -look * 8f : 0f;
            float extension = state == State.Active && !Flying && move != Move.Pounce
                ? look * Mathf.Lerp(0.17f, 0.02f, Mathf.Clamp01(elapsed / ActiveTime())) : 0f;
            if (state == State.HookStun)
            {
                float bounce = Mathf.Clamp01(elapsed / Mathf.Min(0.28f, hookStunDuration));
                extension = -hookDirection * 0.23f * Mathf.Sin(bounce * 2f * Mathf.PI) * (1f - bounce);
            }
            art.transform.SetLocalPositionAndRotation(artOrigin + new Vector3(extension, bob, 0f), Quaternion.Euler(0, 0, lean));

            cue.enabled = !Flying && move == Move.Shear && state == State.Active;
            if (cue.enabled)
            {
                cue.flipX = look < 0;
                cue.color = new Color(1f, 0.48f, 0.48f, 1f - Mathf.Clamp01(elapsed / ActiveTime()));
                cue.transform.localPosition = new Vector3(look * 1.15f, 0.64f, 0f);
            }
        }
    }
}
