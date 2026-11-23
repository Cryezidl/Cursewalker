using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TCT.Gameplay
{
    [RequireComponent(typeof(PlayerController), typeof(PlayerInputReader), typeof(Rigidbody2D))]
    public class ArenaHeroVisuals : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer art;
        [SerializeField] private AnimationClip idle, walk, run, air, land, attack, hurt, defeat;
        private PlayerController movement;
        private PlayerInputReader input;
        private Rigidbody2D body;
        private AnimationClip current, swingClip, displayed;
        private DemoExpedition expedition;
        private PlayableGraph graph;
        private AnimationPlayableOutput output;
        private AnimationClipPlayable playable;
        private float started;
        private bool wasGrounded;
        private int attackDirection;
        public float StrikeContactDelay => 1f / (swingClip ? swingClip : attack).frameRate;

        private void Awake()
        {
            var animator = art.gameObject.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Hero sprite clips");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            output = AnimationPlayableOutput.Create(graph, "Sprites", animator);
            expedition = GetComponent<DemoExpedition>();
            movement = GetComponent<PlayerController>();
            input = GetComponent<PlayerInputReader>();
            body = GetComponent<Rigidbody2D>();
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        public void ResetPose()
        {
            wasGrounded = false;
            Show(idle);
        }

        public void Swing(int facing, AnimationClip weaponClip)
        {
            attackDirection = facing;
            swingClip = weaponClip ? weaponClip : attack;
            Show(swingClip);
        }

        public void Hit(bool fatal) => Show(fatal ? defeat : hurt);

        private void Show(AnimationClip clip)
        {
            current = clip;
            started = Time.time;
        }

        private void LateUpdate()
        {
            bool grounded = movement.IsGrounded;
            float elapsed = Time.time - started;
            bool locked = current == defeat ||
                ((current == hurt || current == swingClip) && elapsed < current.length);
            if (!locked)
            {
                AnimationClip next;
                if (!grounded) next = air;
                else if (!wasGrounded || (current == land && elapsed < land.length)) next = land;
                else if (Mathf.Abs(body.linearVelocity.x) < 0.1f) next = idle;
                else next = input.RunHeld ? run : walk;
                if (next != current) Show(next);
            }
            wasGrounded = grounded;
            art.flipX = (current == swingClip ? attackDirection : movement.FacingDirection) < 0;
            var weapon = expedition.Equipped;
            var resolved = current == swingClip || !weapon ? current : weapon.ResolvePose(current);
            if (resolved != displayed)
            {
                if (playable.IsValid()) graph.DestroyPlayable(playable);
                playable = AnimationClipPlayable.Create(graph, resolved);
                output.SetSourcePlayable(playable);
                displayed = resolved;
            }
            float time = Time.time - started;
            if (current == air)
            {
                float vertical = body.linearVelocity.y;
                int frame = vertical > 1.4f ? 0 : vertical < -1.4f ? 2 : 1;
                time = frame / displayed.frameRate;
            }
            else if (displayed.isLooping) time = Mathf.Repeat(time, displayed.length);
            else time = Mathf.Min(time, displayed.length);
            playable.SetTime(time);
            graph.Evaluate(0f);
        }
    }
}
