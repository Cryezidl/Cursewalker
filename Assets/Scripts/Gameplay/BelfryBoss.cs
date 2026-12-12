using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using ChargeFrame = TCT.Gameplay.BelfryBossVisuals.ChargeFrame;
using KnellFrame = TCT.Gameplay.BelfryBossVisuals.KnellFrame;
using LeapFrame = TCT.Gameplay.BelfryBossVisuals.LeapFrame;

namespace TCT.Gameplay
{
    internal sealed class BelfryBoss : MonoBehaviour, IMeleeTarget
    {
        private enum Move { None, Sweep, Charge, Leap, Spikes, Knell, Tether, Summon, Scream }
        private enum State { Approach, Windup, Active, Recover, Transforming, Intro }
        internal const float MaxHealth = 4000f;
        private const float Margin = 2.2f;
        private const float ScreamDuration = 1.25f;
        private const float SweepInterval = 0.34f;
        private const float ChargeDuration = 0.72f;
        private const float ChargeClearance = 1.15f;
        private const float SolidWidth = 2.25f;
        private const float KnellWaveInterval = 0.47f;
        private readonly float[] availableAt = new float[(int)Move.Scream + 1];
        private readonly List<BloodEnemy> summons = new(4);
        private readonly float[] waveX = new float[2];
        private readonly int[] waveDirection = new int[2];
        private readonly bool[] waveContact = new bool[2];
        private DemoExpedition expedition;
        private ArenaFighter hero;
        private PlayerController movement;
        private Rigidbody2D heroBody;
        private VillageRoute route;
        private VillageEnemySpawner spawner;
        private BelfryBossVisuals art;
        private BelfryAbsorption absorption;
        private Rigidbody2D body;
        private BoxCollider2D solid, hurtbox;
        private Vector2 position;
        private BelfryTether tether;
        private State state;
        private Move move, previous;
        private float since, wait, aim, origin, facing = 1f, bodyHeight, stance, guard, nextDrain, nextSummon;
        private float lastHeroX, lastFlash, phaseTime, spikeX, summonsVulnerableAt;
        private int strike;
        private bool phaseTwo, connected, chargeContact, ended;
        private CinemachineCamera cameraRig;
        private CinemachinePositionComposer composer;
        private CinemachineConfiner2D confiner;
        private bool oldConfinerEnabled;
        private Transform oldTarget, cameraTarget;
        private Camera gameplayCamera;
        private Vector3 oldOffset;
        private Vector2 introCameraStart;
        private float oldSize, baseFightSize;

        internal float Health { get; private set; } = MaxHealth;
        internal bool IntroActive => state == State.Intro && !ended;
        internal string Cue => IntroActive ? "Поглощение" : state == State.Transforming ? "Колокол просыпается" :
            connected ? "Переруби пуповину" : state != State.Windup ? "" : move switch
            {
                Move.Sweep => "Костяные лезвия",
                Move.Charge => "Рывок · прыгай",
                Move.Leap => "Прыжок · покинь метку",
                Move.Spikes => "Шипы · покинь метку",
                Move.Knell => "Набат · две волны",
                Move.Tether => "Пуповина · прыгай",
                Move.Summon => "Призыв тварей",
                Move.Scream => "Кровавый крик · блок к боссу",
                _ => ""
            };

        public bool IsAlive => !ended && Health > 0;
        float IMeleeTarget.ExecutableHealth => 0f;
        bool IMeleeTarget.IsInVerticalKnockback => false;
        bool IMeleeTarget.IsAirborne => false;
        MeleeTargetType IMeleeTarget.TargetType => MeleeTargetType.Boss;

        private float Left => route.EncounterStart + Margin;
        private float Right => route.EncounterEnd - Margin;
        private float HeroX => heroBody.position.x;
        private Vector2 Feet => new(HeroX, movement.FeetY);
        private float X => position.x;
        private float Floor => route.RoadSurface;
        private Vector2 Chest => (Vector2)transform.position + new Vector2(facing * 0.48f, bodyHeight * 0.59f);
        private float Elapsed => Time.time - since;
        private int SweepHits => phaseTwo ? 3 : 2;
        private bool IsLowCharge => move == Move.Charge && state is State.Windup or State.Active;
        private bool IsCrouching => IsLowCharge || (move == Move.Leap && state == State.Windup);
        private bool IsKneeling => (move is Move.Charge or Move.Leap or Move.Spikes) && state == State.Recover;
        private float PoseHeight => bodyHeight * (IsCrouching ? 0.43f : IsKneeling ? 0.59f : 1f);
        private bool CanAdvance => !ended && hero && !hero.Defeated && !expedition.MenuBlocksGameplay;

        internal void Begin(DemoExpedition owner, ArenaFighter fighter, VillageRoute arena, VillageEnemySpawner village)
        {
            expedition = owner;
            hero = fighter;
            movement = hero.GetComponent<PlayerController>();
            heroBody = hero.GetComponent<Rigidbody2D>();
            route = arena;
            spawner = village;
            float x = Mathf.Clamp(route.BellX, Left, Right);
            position = new Vector2(x, Floor);
            transform.position = position;
            facing = HeroX < x ? -1f : 1f;
            lastHeroX = HeroX;
            bodyHeight = movement.BodyHeight * 5f;
            gameObject.layer = LayerMask.NameToLayer("EnemyHurtbox");
            hurtbox = gameObject.AddComponent<BoxCollider2D>();
            hurtbox.isTrigger = true;
            hurtbox.enabled = false;

            body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var collision = new GameObject("Boss Body") { layer = LayerMask.NameToLayer("BossBody") };
            collision.transform.SetParent(transform, false);
            solid = collision.AddComponent<BoxCollider2D>();
            solid.excludeLayers = ~(1 << hero.gameObject.layer);
            solid.enabled = false;

            art = new BelfryBossVisuals(transform, bodyHeight);
            SetState(State.Intro, BelfryAbsorption.Duration);
            hero.HoldForCinematic();
            absorption = new BelfryAbsorption(transform, FindObjectsByType<BloodEnemy>(), Chest);
            if (spawner) spawner.ForgetSpawns();
            PrepareCamera();
            Render();
        }

        internal void End()
        {
            if (ended) return;
            if (IntroActive && movement && !hero.Defeated) movement.SetLocomotionBlocked(false);
            ClearAbsorption();
            ended = true;
            if (hurtbox) hurtbox.enabled = false;
            if (solid) solid.enabled = false;
            RemoveTether();
            foreach (var enemy in summons)
            {
                if (!enemy) continue;
                enemy.gameObject.SetActive(false);
                Destroy(enemy.gameObject);
            }
            summons.Clear();
            if (cameraRig)
            {
                cameraRig.Follow = oldTarget;
                cameraRig.Lens.OrthographicSize = oldSize;
                if (composer) composer.TargetOffset = oldOffset;
                if (confiner) confiner.enabled = oldConfinerEnabled;
            }
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void FixedUpdate()
        {
            if (!CanAdvance) return;

            float delta = Time.deltaTime;
            stance = Mathf.Abs(HeroX - lastHeroX) > delta * 1.25f
                ? Mathf.MoveTowards(stance, 0f, delta * 2f)
                : Mathf.MoveTowards(stance, 1f, delta * 0.65f);
            guard = Mathf.MoveTowards(guard, hero.IsGuarding ? 1f : 0f, delta * 0.85f);
            lastHeroX = HeroX;

            switch (state)
            {
                case State.Intro:
                    if (Elapsed >= wait)
                    {
                        ClearAbsorption();
                        EnableBodyCollision();
                        movement.SetLocomotionBlocked(false);
                        hurtbox.enabled = true;
                        SetState(State.Approach, 0.38f);
                    }
                    break;
                case State.Approach: Approach(); break;
                case State.Windup:
                    if (Elapsed >= wait) Commit();
                    break;
                case State.Active: AdvanceAttack(); break;
                case State.Recover:
                case State.Transforming:
                    if (Elapsed >= wait) SetState(State.Approach);
                    break;
            }
        }

        private void Update()
        {
            if (!CanAdvance || Time.deltaTime <= 0f) return;

            if (IntroActive) absorption.Render(Elapsed, Chest);
            else if (move == Move.Scream && state == State.Active && absorption != null)
                absorption.Render(Elapsed * BelfryAbsorption.Duration / ScreamDuration, Chest);
            Render();
            UpdateCamera();
        }

        private void EnableBodyCollision()
        {
            // The player may already be standing where the boss materializes.
            float separation = SolidWidth * 0.5f + movement.BodyHalfWidth;
            if (Mathf.Abs(HeroX - X) < separation && Feet.y < Floor + solid.size.y &&
                Feet.y + movement.BodyHeight > Floor)
            {
                heroBody.position = new Vector2(X + (separation + 0.025f) * facing, heroBody.position.y);
            }
            solid.enabled = true;
        }

        private void Approach()
        {
            if (!phaseTwo && Health <= MaxHealth * 0.5f)
            {
                phaseTwo = true;
                nextSummon = Time.time + 5f;
                availableAt[(int)Move.Scream] = Time.time + 8f;
                phaseTime = Time.time;
                expedition.RingBelfry();
                SetState(State.Transforming, 1.25f);
                return;
            }

            float distance = Mathf.Abs(HeroX - X);
            facing = HeroX < X ? -1f : 1f;
            if (Elapsed < wait) return;

            float edgeSpace = facing > 0f ? Right - HeroX : HeroX - Left;
            float chargeEnd = HeroX + facing * 3f;
            float time = Time.time;
            Move chosen = Move.None;
            float best = 0f;
            Offer(Move.Sweep, distance <= 5.2f ? 5f - guard : 0f);
            Offer(Move.Charge, distance is >= 4.8f and <= 12f && edgeSpace >= 3f ? 5.3f : 0f);
            Offer(Move.Leap, distance is >= 5.5f and <= 16f ? 3f + (1f - stance) : 0f);
            Offer(Move.Spikes, distance < 15f ? 1f + 3.2f * stance + 2.7f * guard + (edgeSpace < 3f ? 1.5f : 0f) : 0f);
            if (phaseTwo)
            {
                Offer(Move.Knell, distance is >= 3.8f and <= 13f &&
                    HeroX > route.EncounterStart + 2f && HeroX < route.EncounterEnd - 2f ? 5.1f : 0f);
                Offer(Move.Tether, distance is >= 3f and <= 9f ? 3.7f + guard : 0f);
                summons.RemoveAll(enemy => !enemy || !enemy.IsAlive);
                if (summons.Count > 0)
                {
                    if (time >= summonsVulnerableAt) Offer(Move.Scream, 10f);
                }
                else
                {
                    if (time >= nextSummon && spawner) Offer(Move.Summon, 8f);
                    if (distance <= 12f) Offer(Move.Scream, 4.5f);
                }
            }
            if (chosen != Move.None)
            {
                BeginMove(chosen, chosen switch
                {
                    Move.Charge => chargeEnd,
                    Move.Leap => Mathf.Clamp(HeroX, Left, Right),
                    _ => HeroX
                });
                return;
            }

            // Preserve room for the player to move around the boss on the open approach.
            float destination = Mathf.Clamp(HeroX - 3.2f * facing, Left, Right);
            float pursuitSpeed = Mathf.Lerp(2.65f, 8.5f, Mathf.InverseLerp(12f, 25f, distance));
            SetPosition(Mathf.MoveTowards(X, destination, pursuitSpeed * Time.deltaTime));

            void Offer(Move candidate, float weight)
            {
                if (weight <= 0f || candidate == previous || time < availableAt[(int)candidate]) return;
                weight += Random.Range(-1.25f, 1.25f);
                if (weight <= best) return;
                best = weight;
                chosen = candidate;
            }
        }

        private void BeginMove(Move next, float target)
        {
            origin = X;
            aim = target;
            move = previous = next;
            strike = 0;
            chargeContact = false;
            availableAt[(int)move] = Time.time + (move switch
            {
                Move.Spikes => 7f,
                Move.Knell => 11f,
                Move.Tether => 10f,
                Move.Scream => 14f,
                Move.Leap => 5.5f,
                _ => 4.5f
            });
            if (move == Move.Scream) expedition.SpeakBelfry("Кровавый Звонарь — Это моя кровь!");
            SetState(State.Windup, move switch
            {
                Move.Charge => 0.9f,
                Move.Leap => 0.85f,
                Move.Spikes => 0.85f,
                Move.Knell => 1f,
                Move.Tether => 0.8f,
                Move.Summon => 0.9f,
                Move.Scream => 1.1f,
                _ => 0.68f
            });
        }

        private void Commit()
        {
            SetState(State.Active);
            AdvanceAttack();
        }

        private void AdvanceAttack()
        {
            float t = Elapsed;
            switch (move)
            {
                case Move.Sweep:
                    if (t < strike * SweepInterval) return;
                    if (strike >= SweepHits)
                    {
                        Recover(1f);
                        return;
                    }
                    float ahead = (HeroX - X) * facing;
                    if (ahead is >= -0.5f and <= 5.2f && Feet.y - Floor <= 2.1f)
                        hero.ReceiveAttack(24f, transform.position);
                    strike++;
                    break;

                case Move.Charge:
                    float progress = Mathf.Clamp01(t / ChargeDuration);
                    float lastX = X;
                    SetPosition(Mathf.Lerp(origin, aim, 1f - Mathf.Pow(1f - progress, 1.55f)));
                    float contactRange = SolidWidth * 0.5f + movement.BodyHalfWidth;
                    if (!chargeContact && HeroX >= Mathf.Min(lastX, X) - contactRange &&
                        HeroX <= Mathf.Max(lastX, X) + contactRange && Feet.y < Floor + ChargeClearance)
                    {
                        chargeContact = true;
                        hero.ReceiveAttack(34f, position, bypassGuard: true);
                    }
                    if (progress >= 1f) Recover(1.5f);
                    break;

                case Move.Leap:
                    if (strike == 0)
                    {
                        float jump = Mathf.Clamp01(t / 0.56f);
                        SetPosition(Mathf.Lerp(origin, aim, jump), 3.15f * 4f * jump * (1f - jump));
                        if (jump < 1f) return;
                        GroundHit(aim, 2f, 1.55f, 42f);
                        LaunchWaves(oppositeDirections: true);
                        strike = 1;
                    }
                    if (AdvanceWaves(Mathf.Max(0f, t - 0.56f), 0f, 10f, 0.65f, 5.5f, 26f))
                        Recover(1.5f);
                    break;

                case Move.Spikes:
                    spikeX = aim;
                    GroundHit(aim, 1.35f, 2.4f, 33f);
                    if (++strike < (phaseTwo ? 3 : 1))
                    {
                        aim = HeroX;
                        SetState(State.Windup, 0.68f);
                    }
                    else Recover(2f);
                    break;

                case Move.Knell:
                    if (strike == 0)
                    {
                        LaunchWaves(oppositeDirections: false);
                        expedition.RingBelfry();
                        strike = 1;
                    }
                    if (AdvanceWaves(t, KnellWaveInterval, 14f, 1.05f, 17f, 48f)) Recover(2f);
                    break;

                case Move.Tether:
                    if (connected)
                    {
                        if (t >= 3.6f || Mathf.Abs(HeroX - X) > 11f) Recover(2f);
                        else if (Time.time >= nextDrain)
                        {
                            float before = hero.Health;
                            hero.DrainHealth(7f);
                            Health = Mathf.Min(MaxHealth, Health + before - hero.Health);
                            nextDrain = Time.time + 0.5f;
                        }
                    }
                    else if (strike == 0)
                    {
                        strike = 1;
                        float before = hero.Health;
                        if (Mathf.Abs(HeroX - aim) <= 1.25f && Feet.y < Floor + 0.85f &&
                            hero.ReceiveAttack(8f, transform.position, bypassGuard: true) == HitOutcome.Landed)
                        {
                            Health = Mathf.Min(MaxHealth, Health + before - hero.Health);
                            AttachTether();
                        }
                        else Recover(2f);
                    }
                    break;

                case Move.Summon:
                    int count = spawner.BelfrySummonCount;
                    for (int i = 0; i < count; i++)
                    {
                        float x = Mathf.Clamp(X + (i - (count - 1) * 0.5f) * 1.5f, Left, Right);
                        var enemy = spawner.SpawnBelfryEnemy(i, this, new Vector2(x, Floor + 0.06f),
                            route.EncounterStart, route.EncounterEnd, 1.1f + 0.15f * i);
                        if (enemy) summons.Add(enemy);
                    }
                    nextSummon = Time.time + 30f;
                    summonsVulnerableAt = Time.time + 7f;
                    Recover(1.2f);
                    break;

                case Move.Scream:
                    if (strike == 0)
                    {
                        strike = 1;
                        ResolveScream();
                    }
                    if (t >= ScreamDuration)
                    {
                        ClearAbsorption();
                        Recover(1.3f);
                    }
                    break;
            }
        }

        private void ResolveScream()
        {
            float stolenFromHero = hero.ReceiveBelfryScream(36f, transform.position);
            float stolen = stolenFromHero;
            foreach (var enemy in summons)
                if (enemy && enemy.IsAlive) stolen += enemy.Health;

            Health = Mathf.Min(MaxHealth, Health + stolen);
            absorption = new BelfryAbsorption(transform, summons.ToArray(), Chest,
                stolenFromHero > 0f ? heroBody.position : (Vector2?)null);
            summons.Clear();
            expedition.RoarBelfry();
        }

        private void LaunchWaves(bool oppositeDirections)
        {
            for (int i = 0; i < waveX.Length; i++)
            {
                waveX[i] = X;
                waveDirection[i] = (int)facing * (oppositeDirections && i == 1 ? -1 : 1);
                waveContact[i] = false;
            }
        }

        private bool AdvanceWaves(float t, float interval, float speed, float height, float range, float damage)
        {
            for (int i = 0; i < waveX.Length; i++)
            {
                float age = t - i * interval;
                bool visible = age >= 0f && age <= range / speed;
                float lastX = waveX[i];
                float currentX = X + waveDirection[i] * Mathf.Clamp(age * speed, 0f, range);
                waveX[i] = currentX;
                if (age >= 0f && currentX >= route.EncounterStart && currentX < route.EncounterEnd &&
                    !waveContact[i] && HeroX >= Mathf.Min(lastX, currentX) - 0.35f &&
                    HeroX <= Mathf.Max(lastX, currentX) + 0.35f &&
                    Feet.y <= Floor + height)
                {
                    waveContact[i] = true;
                    hero.ReceiveAttack(damage, new Vector2(currentX, Floor), bypassGuard: true);
                }
                art.Wave(i, visible && currentX >= route.EncounterStart && currentX < route.EncounterEnd,
                    new Vector2(currentX, Floor), height);
            }
            return t > range / speed + (waveX.Length - 1) * interval;
        }

        private void GroundHit(float x, float radius, float height, float damage)
        {
            if (Mathf.Abs(HeroX - x) <= radius && Feet.y <= Floor + height)
                hero.ReceiveAttack(damage, new Vector2(x, Floor), bypassGuard: true);
        }

        private void AttachTether()
        {
            connected = true;
            nextDrain = Time.time + 0.5f;
            var target = new GameObject("Пуповина");
            target.layer = gameObject.layer;
            target.transform.SetParent(transform, true);
            tether = target.AddComponent<BelfryTether>();
            tether.Begin(this);
        }

        internal void CutTether() => Recover(2f);
        private void RemoveTether()
        {
            connected = false;
            if (!tether) return;
            tether.gameObject.SetActive(false);
            Destroy(tether.gameObject);
            tether = null;
        }

        private void Recover(float duration)
        {
            RemoveTether();
            art.Wave(0, false, default, 0f);
            art.Wave(1, false, default, 0f);
            SetState(State.Recover, duration);
        }

        internal bool SummonsHoldAttacks => (move is Move.Knell or Move.Scream) && (state is State.Windup or State.Active);

        private void SetState(State next, float duration = 0f)
        {
            state = next;
            since = Time.time;
            wait = duration;
            float height = IsLowCharge ? ChargeClearance : PoseHeight;
            if (solid.size.y != height)
            {
                solid.size = new Vector2(SolidWidth, height);
                solid.offset = Vector2.up * (height * 0.5f);
            }
        }

        private void SetPosition(float x, float height = 0f)
        {
            // The encounter spans one continuous road. Props and boundary colliders
            // on the Ground layer must never act as a platform under the boss.
            position = new Vector2(x, Floor + height);
            body.MovePosition(position);
        }

        void IMeleeTarget.Hit(MeleeHit hit)
        {
            if (!IsAlive || IntroActive || hit.Damage <= 0f || hero.Defeated) return;
            Health = Mathf.Max(0f, Health - hit.Damage);
            lastFlash = Time.time + 0.09f;
            if (Health == 0f) expedition.DefeatBelfryBoss(this);
        }

        private void Render()
        {
            bool windup = state == State.Windup;
            bool sweeping = move == Move.Sweep && (windup || state == State.Active);
            float pose = move == Move.Sweep && state == State.Active
                ? Mathf.PingPong(1f + 2f * Elapsed / SweepInterval, 1f) : windup ? Mathf.Clamp01(Elapsed / wait) : 0f;
            float effectiveHeight = PoseHeight;
            Vector2 size = new(IsCrouching ? 3f : SolidWidth, effectiveHeight);
            hurtbox.size = size;
            hurtbox.offset = Vector2.up * (size.y * 0.5f);
            bool flash = Time.time < lastFlash;
            art.Pose(facing, effectiveHeight / bodyHeight, sweeping, pose, phaseTwo,
                flash, state == State.Transforming, Time.time - phaseTime, windup,
                move == Move.Knell, IsKneeling && move is Move.Charge or Move.Spikes);
            art.PoseAttack(GetChargeFrame(), GetKnellFrame(), GetLeapFrame(pose), phaseTwo, facing, flash);
            // The first hit is at zero, with each following hit one beat later.
            float? sweepBeat = move == Move.Sweep ? state switch
            {
                State.Windup => (Elapsed - wait) / SweepInterval,
                State.Active => Elapsed / SweepInterval,
                State.Recover => SweepHits + Elapsed / SweepInterval,
                _ => null
            } : null;
            art.PoseSweep(sweepBeat, SweepHits);
            if (IntroActive) art.Absorb(Elapsed);
            else if (move == Move.Scream && (state is State.Windup or State.Active))
                art.Absorb(windup ? Mathf.Lerp(0.35f, 1.4f, pose) : 1.4f + Elapsed);

            bool groundMarker = windup && move is Move.Leap or Move.Spikes or Move.Charge;
            float radius = move == Move.Charge ? Mathf.Abs(aim - X) * 0.5f : move == Move.Leap ? 2f : 1.35f;
            float center = move == Move.Charge ? (X + aim) * 0.5f : aim;
            art.Marker(groundMarker, groundMarker ? new Vector2(center, Floor) : default, radius, pose);
            bool spikes = move == Move.Spikes && (state == State.Recover || (windup && strike > 0));
            spikes &= Elapsed < 0.26f;
            art.Spikes(spikes, spikes ? new Vector2(spikeX, Floor) : default);
            bool tetherCue = move == Move.Tether && windup;
            Vector2 hand = (Vector2)transform.position + new Vector2(facing * 0.65f, 0.72f);
            Vector2 end = connected ? heroBody.position : tetherCue
                ? new Vector2(aim, Floor + 0.65f) : default;
            art.Tether(connected || tetherCue, hand, end, connected);
            if (tether) tether.Align(hand, end);
        }

        private ChargeFrame? GetChargeFrame()
        {
            if (phaseTwo || move != Move.Charge) return null;

            float elapsed = Elapsed;
            return state switch
            {
                State.Windup => elapsed < wait * 0.44f ? ChargeFrame.Anticipation : ChargeFrame.Crouch,
                State.Active => (elapsed / ChargeDuration) switch
                {
                    < 0.14f => ChargeFrame.Launch,
                    < 0.35f => ChargeFrame.Extend,
                    < 0.51f => ChargeFrame.Contact,
                    < 0.79f => ChargeFrame.Gather,
                    _ => ChargeFrame.Extend
                },
                State.Recover => elapsed < 0.27f ? ChargeFrame.Brake : ChargeFrame.Recover,
                _ => null
            };
        }

        private KnellFrame? GetKnellFrame()
        {
            if (move != Move.Knell) return null;

            const float tollHold = 0.12f;
            const float followThroughHold = 0.26f;
            float elapsed = Elapsed;
            return state switch
            {
                State.Windup => (elapsed / wait) switch
                {
                    < 0.20f => KnellFrame.Anticipation,
                    < 0.62f => KnellFrame.Windup,
                    _ => KnellFrame.ChestOpening
                },
                State.Active => elapsed switch
                {
                    < tollHold => KnellFrame.FirstToll,
                    < KnellWaveInterval => KnellFrame.Recoil,
                    < KnellWaveInterval + tollHold => KnellFrame.SecondToll,
                    < KnellWaveInterval + tollHold + followThroughHold => KnellFrame.FollowThrough,
                    _ => KnellFrame.Settle
                },
                _ => null
            };
        }

        private LeapFrame? GetLeapFrame(float windupProgress)
        {
            if (move != Move.Leap || state != State.Windup) return null;

            return windupProgress switch
            {
                < 0.30f => LeapFrame.Anticipation,
                < 0.72f => LeapFrame.ThighRupture,
                _ => LeapFrame.DeepCrouch
            };
        }

        private void PrepareCamera()
        {
            cameraRig = FindAnyObjectByType<CinemachineCamera>();
            if (!cameraRig) return;
            composer = cameraRig.GetComponent<CinemachinePositionComposer>();
            confiner = cameraRig.GetComponent<CinemachineConfiner2D>();
            oldTarget = cameraRig.Follow;
            oldSize = cameraRig.Lens.OrthographicSize;
            gameplayCamera = Camera.main;
            if (composer)
            {
                oldOffset = composer.TargetOffset;
                composer.TargetOffset = Vector3.zero;
            }
            introCameraStart = gameplayCamera ? (Vector2)gameplayCamera.transform.position : heroBody.position + (Vector2)oldOffset;
            cameraTarget = new GameObject("Кадр боя со Звонарём").transform;
            cameraTarget.position = introCameraStart;
            cameraRig.Follow = cameraTarget;
            baseFightSize = Mathf.Max(oldSize, bodyHeight * 0.66f + 1.2f);
            if (confiner)
            {
                oldConfinerEnabled = confiner.enabled;
                confiner.enabled = false;
            }
            UpdateCamera();
        }

        private void UpdateCamera()
        {
            if (!cameraTarget || !cameraRig) return;

            float aspect = gameplayCamera ? Mathf.Max(0.5f, gameplayCamera.aspect) : 16f / 9f;
            float pan = IntroActive ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.65f, Elapsed)) : 1f;
            float bias = IntroActive
                ? Mathf.Lerp(0.67f, 0.5f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.7f, BelfryAbsorption.Duration, Elapsed)))
                : 0.5f;

            Vector2 feet = Feet;
            const float sidePadding = 2.2f;
            float x = Mathf.Lerp(feet.x, X, bias);
            float bottom = Mathf.Min(feet.y, Floor);
            float top = Mathf.Max(feet.y + movement.BodyHeight, transform.position.y + bodyHeight);
            float y = (bottom + top) * 0.5f;

            float horizontalFit = (Mathf.Max(Mathf.Abs(x - feet.x), Mathf.Abs(x - X)) + sidePadding) / aspect;
            float verticalFit = (top - bottom) * 0.5f + 0.9f;
            float size = Mathf.Clamp(Mathf.Max(horizontalFit, verticalFit), baseFightSize, baseFightSize * 1.8f);
            if (IntroActive)
            {
                x = Mathf.Lerp(introCameraStart.x, x, pan);
                y = Mathf.Lerp(introCameraStart.y, y, pan);
                size = Mathf.Lerp(oldSize, size, pan);
            }

            // If the player leaves attack range, keep them inside the frame while
            // the boss catches up instead of framing empty ground between them.
            float heroLead = Mathf.Max(0f, size * aspect - sidePadding);
            x = Mathf.Clamp(x, feet.x - heroLead, feet.x + heroLead);
            float maxRise = Mathf.Max(0f, size - 0.9f);
            y = Mathf.Min(y, feet.y + maxRise);
            cameraRig.Lens.OrthographicSize = size;
            cameraTarget.position = new Vector3(x, y, 0f);
        }

        private void ClearAbsorption()
        {
            absorption?.End();
            absorption = null;
        }

        private void OnDestroy()
        {
            ClearAbsorption();
            if (cameraTarget) Destroy(cameraTarget.gameObject);
            art?.Dispose();
        }
    }

    internal sealed class BelfryTether : MonoBehaviour, IMeleeTarget
    {
        private BelfryBoss owner;
        private int hitsLeft = 2;

        public bool IsAlive => isActiveAndEnabled && hitsLeft > 0 && owner && owner.IsAlive;
        float IMeleeTarget.ExecutableHealth => 0f;
        bool IMeleeTarget.IsInVerticalKnockback => false;
        bool IMeleeTarget.IsAirborne => false;
        MeleeTargetType IMeleeTarget.TargetType => MeleeTargetType.Dummy;

        internal void Begin(BelfryBoss boss)
        {
            owner = boss;
            var box = gameObject.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(0.7f, 1.1f);
        }

        internal void Align(Vector2 hand, Vector2 hero)
        {
            transform.position = Vector2.MoveTowards(hero, hand, 0.85f);
        }

        void IMeleeTarget.Hit(MeleeHit hit)
        {
            if (IsAlive && hit.Damage > 0f && --hitsLeft == 0) owner.CutTether();
        }
    }
}
