using UnityEngine;

namespace TCT.Gameplay
{
    // Drives hand-painted walk / idle (or flap) cycles on top of BloodEnemy's static poses.
    // BloodEnemy sets art.sprite to a pose in Update; whenever that pose is a "rest" pose we
    // swap in a cycle frame here. Attack, hurt and windup poses are left alone.
    [DefaultExecutionOrder(500)]
    public sealed class EnemyInkAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer art;
        [SerializeField] private Sprite[] restPoses = new Sprite[0];
        [SerializeField] private Sprite[] walk = new Sprite[0];
        [SerializeField] private Sprite[] idle = new Sprite[0];
        [Tooltip("World units travelled per full walk cycle.")]
        [SerializeField] private float strideLength = 1.1f;
        [SerializeField] private float idleFps = 5f;
        [Tooltip("Flyers: loop the walk frames by time at this rate and ignore movement.")]
        [SerializeField] private float flapFps = 0f;
        [SerializeField] private float moveThreshold = 0.25f;

        private Vector3 lastPos;
        private float distance, speed, timeOffset;
        private int lastFrame = -1;
        [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.35f;

        public void Configure(SpriteRenderer target, Sprite[] rest, Sprite[] walkFrames, Sprite[] idleFrames,
            float stride, float flap)
        {
            art = target; restPoses = rest; walk = walkFrames; idle = idleFrames; strideLength = stride; flapFps = flap;
        }

        private void OnEnable()
        {
            lastPos = transform.position;
            timeOffset = Random.value * 10f;
        }

        private void LateUpdate()
        {
            if (!art || !art.enabled) return;
            Vector3 p = transform.position;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float dx = Mathf.Abs(p.x - lastPos.x);
            lastPos = p;
            speed = Mathf.Lerp(speed, dx / dt, 1f - Mathf.Exp(-12f * dt));
            if (!IsRest(art.sprite)) return;

            float t = Time.time + timeOffset;
            if (flapFps > 0f && walk.Length > 0)
            {
                int f = (int)(t * flapFps) % walk.Length;
                if (f == 0 && lastFrame != 0) Sfx.Play("Flap", p, 0.35f);
                lastFrame = f;
                art.sprite = walk[f];
                return;
            }
            if (speed > moveThreshold && walk.Length > 0)
            {
                distance += dx;
                float phase = distance / Mathf.Max(0.05f, strideLength);
                int f = (int)(phase * walk.Length) % walk.Length;
                // a footfall on each half of the cycle
                if (f != lastFrame && (f == 0 || f == walk.Length / 2)) Sfx.Play("EnemyStep", p, footstepVolume);
                lastFrame = f;
                art.sprite = walk[f];
            }
            else if (idle.Length > 0)
            {
                art.sprite = idle[(int)(t * idleFps) % idle.Length];
            }
        }

        private bool IsRest(Sprite s)
        {
            if (!s) return false;
            for (int i = 0; i < restPoses.Length; i++) if (restPoses[i] == s) return true;
            // our own frames count as rest too (in case Update didn't overwrite this frame)
            for (int i = 0; i < walk.Length; i++) if (walk[i] == s) return true;
            for (int i = 0; i < idle.Length; i++) if (idle[i] == s) return true;
            return false;
        }
    }
}
