using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TCT.Gameplay
{
    [RequireComponent(typeof(PlayerController), typeof(Rigidbody2D))]
    public class ArenaHeroVisuals : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer art, strikeTrail, guardTrail;
        [SerializeField] private AnimationClip guardClip, scytheGuard;
        [SerializeField] private AnimationClip idle, walk, run, air, land, attack, hurt, defeat;
        private PlayerController movement;
        private ArenaFighter fighter;
        private ParticleSystem healingParticles;
        private Rigidbody2D body;
        private AnimationClip current, swingClip, displayed;
        private DemoExpedition expedition;
        private PlayableGraph graph;
        private AnimationPlayableOutput output;
        private AnimationClipPlayable playable;
        private static readonly int HitFlash = Shader.PropertyToID("_HitFlash");
        private MaterialPropertyBlock hitFlashProperties;
        private const float FlashDuration = 0.16f;
        private float started, flashUntil;
        private float strideDistance, strideSpeed = 4f;
        private bool wasGrounded;
        private int attackDirection, guardFacing;
        private bool guarding, flashApplied, swinging;
        private AttackMove swingMove;
        private Vector3 restPosition;
        private Quaternion restRotation;

        private void Awake()
        {
            restPosition = art.transform.localPosition;
            restRotation = art.transform.localRotation;
            var animator = art.gameObject.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Hero sprite clips");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            output = AnimationPlayableOutput.Create(graph, "Sprites", animator);
            expedition = GetComponent<DemoExpedition>();
            movement = GetComponent<PlayerController>();
            body = GetComponent<Rigidbody2D>();
            fighter = GetComponent<ArenaFighter>();
            CreateHealingParticles();
        }

        private void OnDisable()
        {
            if (healingParticles) healingParticles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (healingParticles) Destroy(healingParticles.gameObject);
        }

        public void ResetPose()
        {
            wasGrounded = false;
            flashUntil = 0f;
            if (healingParticles) healingParticles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            Show(idle);
        }

        public void Swing(int facing, AttackMove move)
        {
            attackDirection = facing;
            swingMove = move;
            swingClip = move.clip ? move.clip : attack;
            swinging = true;
            Show(swingClip);
            Sfx.Play("Swing", body ? body.position : (Vector2)transform.position);
        }

        internal void ShowDash(int facing, AttackMove move, WeaponDefinition weapon, bool grounded)
        {
            AnimationClip pose = grounded ? (run ? run : walk) : air;
            if (pose) move.clip = weapon.ResolvePose(pose);
            move.clipImpact = 0f;
            Swing(facing, move);
        }

        public void EndSwing() => swinging = false;

        public void Hit(bool fatal, bool staggered)
        {
            flashUntil = Time.time + FlashDuration;
            SetHitFlash(1f);
            if (fatal) Show(defeat);
            else if (staggered) Show(hurt);
        }

        private void SetHitFlash(float strength)
        {
            hitFlashProperties ??= new MaterialPropertyBlock();
            art.GetPropertyBlock(hitFlashProperties);
            hitFlashProperties.SetFloat(HitFlash, strength);
            art.SetPropertyBlock(hitFlashProperties);
            flashApplied = strength > 0f;
        }

        public void ShowGuard(bool active, int facing, bool justBlocked)
        {
            guarding = active;
            guardFacing = facing;
            if (!guardTrail) return;
            guardTrail.enabled = active;
            if (!active) return;

            guardTrail.flipX = facing < 0;
            guardTrail.transform.localPosition = new Vector3(facing * 0.55f, 0.03f, 0f);
            guardTrail.color = new Color(0.80f, 0.88f, 1f, justBlocked ? 0.98f : 0.51f);
        }

        public void ShowStrikeEffect(AttackMove move, int facing, Vector2 aim, float progress)
        {
            if (!strikeTrail) return;
            bool visible = move.effect && progress >= 0f && progress < 1f;
            strikeTrail.enabled = visible;
            if (!visible) return;

            strikeTrail.sprite = move.effect;
            strikeTrail.flipX = facing < 0;
            strikeTrail.flipY = move.flipEffectVertically;
            strikeTrail.color = new Color(1f, 1f, 1f, (1f - progress) * 0.92f);
            float scale = move.effectWidth / move.effect.bounds.size.x * Mathf.Lerp(0.84f, 1.08f, progress);
            float turn = aim.x == 0f ? 90f * aim.y * facing : 0f;
            Quaternion rotation = Quaternion.Euler(0f, 0f, turn);
            strikeTrail.transform.SetLocalPositionAndRotation(
                rotation * new Vector3(move.effectOffset.x * facing, move.effectOffset.y, 0f),
                rotation * Quaternion.Euler(0f, 0f, move.effectAngle * facing));
            strikeTrail.transform.localScale = new Vector3(scale, scale, 1f);
        }

        private void CreateHealingParticles()
        {
            Material material = strikeTrail ? strikeTrail.sharedMaterial : null;
            if (!fighter || !material) return;

            var emitter = new GameObject("Healing particles");
            emitter.SetActive(false);
            emitter.transform.SetParent(transform, false);
            emitter.transform.localPosition = restPosition + Vector3.up * 0.36f;
            healingParticles = emitter.AddComponent<ParticleSystem>();

            var main = healingParticles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 36;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.62f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.105f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.26f, 0.79f, 0.39f, 0.9f), new Color(0.65f, 1f, 0.58f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = healingParticles.emission;
            emission.rateOverTime = 34f;
            var shape = healingParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.42f;
            shape.scale = new Vector3(1f, 0.7f, 1f);

            var velocity = healingParticles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.55f), new GradientAlphaKey(0f, 1f) });
            var color = healingParticles.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            var renderer = healingParticles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingLayerID = art.sortingLayerID;
            renderer.sortingOrder = art.sortingOrder + 1;
            emitter.SetActive(true);
        }

        private void UpdateHealingParticles()
        {
            if (!healingParticles || fighter.IsHealing == healingParticles.isEmitting) return;

            if (fighter.IsHealing)
            {
                healingParticles.Play(false);
                healingParticles.Emit(8);
            }
            else healingParticles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private void Show(AnimationClip clip)
        {
            current = clip;
            started = Time.time;
        }

        private void LateUpdate()
        {
            UpdateHealingParticles();
            bool grounded = movement.IsGrounded;
            float elapsed = Time.time - started;
            var weapon = expedition.Equipped;
            AnimationClip brace = weapon && weapon.bladeOutline.Length > 1 && scytheGuard ? scytheGuard : guardClip;
            if (guarding && brace)
            {
                if (current != brace) Show(brace);
            }
            bool locked = (guarding && current == brace) || current == defeat || swinging ||
                (current == hurt && elapsed < current.length);
            if (!locked)
            {
                AnimationClip next;
                if (!grounded) next = air;
                else if (!wasGrounded || (current == land && elapsed < land.length)) next = land;
                else if (Mathf.Abs(body.linearVelocity.x) < 0.1f) next = idle;
                else next = run ? run : walk;
                if (next != current) Show(next);
            }
            wasGrounded = grounded;
            art.flipX = (guarding ? guardFacing : current == swingClip ? attackDirection : movement.FacingDirection) < 0;
            var resolved = current == swingClip || !weapon ? current : weapon.ResolvePose(current);
            if (resolved != displayed)
            {
                if (playable.IsValid()) graph.DestroyPlayable(playable);
                playable = AnimationClipPlayable.Create(graph, resolved);
                output.SetSourcePlayable(playable);
                displayed = resolved;
            }
            float time = Mathf.Max(0f, Time.time - started);
            if (swinging && current == swingClip)
            {
                float impact = Mathf.Clamp(swingMove.clipImpact, 0f, displayed.length);
                time = time < swingMove.startup
                    ? Mathf.Lerp(0f, impact, time / swingMove.startup)
                    : Mathf.Lerp(impact, displayed.length,
                        (time - swingMove.startup) / (swingMove.active + swingMove.recovery));
            }
            else if (current == air)
            {
                float vertical = body.linearVelocity.y;
                int frame = vertical > 1.4f ? 0 : vertical < -1.4f ? 2 : 1;
                time = frame / displayed.frameRate;
            }
            else if (current == run || current == walk)
            {
                // advance the gait by distance covered, so feet don't skate while speeding up or slowing down
                float vx = Mathf.Abs(body.linearVelocity.x);
                strideSpeed = Mathf.Max(strideSpeed, vx);
                strideDistance += vx * Time.deltaTime;
                time = Mathf.Repeat(strideDistance / strideSpeed, displayed.length);
            }
            else if (displayed.isLooping) time = Mathf.Repeat(time, displayed.length);
            else time = Mathf.Min(time, displayed.length);
            playable.SetTime(time);
            art.transform.SetLocalPositionAndRotation(restPosition, restRotation);
            graph.Evaluate(0f);
            float flash = Mathf.Clamp01((flashUntil - Time.time) / FlashDuration);
            if (flash > 0f || flashApplied) SetHitFlash(flash);
            if (art.flipX && (current == swingClip || guarding))
            {
                Vector3 nudge = art.transform.localPosition - restPosition;
                nudge.x = -nudge.x;
                art.transform.localPosition = restPosition + nudge;
                Vector3 angles = art.transform.localEulerAngles;
                angles.z = -angles.z;
                art.transform.localEulerAngles = angles;
            }
        }
    }
}
