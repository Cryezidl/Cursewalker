using UnityEngine;

namespace TCT.Gameplay
{
    /// Secondary motion and foley for the hero on top of the sprite clips:
    /// squash on landing, stretch on take-off, a lean into speed, footsteps paced by distance.
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(PlayerController))]
    public sealed class HeroMotion : MonoBehaviour
    {
        [SerializeField] private Transform art;
        [SerializeField] private float stepDistance = 1.05f;
        [SerializeField] private float maxLean = 4f;
        [Tooltip("Distance from the art pivot down to the feet, in local units, so squash keeps the feet planted.")]
        [SerializeField] private float pivotToFeet = 0.5f;

        private PlayerController movement;
        private Rigidbody2D body;
        private ArenaFighter fighter;
        private Vector3 baseScale;
        private bool wasGrounded = true;
        private float squash, squashVel, lean, stepAccum, fallSpeed;
        private int lastFacing = 1;

        private void Awake()
        {
            movement = GetComponent<PlayerController>();
            body = GetComponent<Rigidbody2D>();
            fighter = GetComponent<ArenaFighter>();
            if (art) baseScale = art.localScale;
        }

        private void LateUpdate()
        {
            if (!art) return;
            float dt = Time.deltaTime;
            bool grounded = movement.IsGrounded;
            Vector2 v = body.linearVelocity;
            bool alive = !fighter || !fighter.Defeated;

            if (!grounded) fallSpeed = Mathf.Max(fallSpeed, -v.y);
            if (grounded && !wasGrounded && alive)
            {
                float k = Mathf.InverseLerp(2f, 16f, fallSpeed);
                squash = -0.10f - 0.14f * k;                     // flatten on impact
                Sfx.Play("Land", body.position, 0.45f + 0.55f * k);
                stepAccum = 0f;
            }
            if (!grounded && wasGrounded && v.y > 1.5f && alive)
            {
                squash = 0.12f;                                  // stretch on take-off
                Sfx.Play("Jump", body.position, 0.7f);
            }
            if (grounded) fallSpeed = 0f;

            if (grounded && alive && Mathf.Abs(v.x) > 0.6f)
            {
                stepAccum += Mathf.Abs(v.x) * dt;
                if (stepAccum >= stepDistance)
                {
                    stepAccum -= stepDistance;
                    Sfx.Play("Step", body.position, Mathf.Lerp(0.5f, 0.85f, Mathf.Abs(v.x) / 8f));
                }
            }

            int facing = movement.FacingDirection;
            if (facing != lastFacing && grounded && alive) squash = Mathf.Min(squash, -0.05f);
            lastFacing = facing;

            // springy return to rest
            squashVel += (-squash * 260f - squashVel * 22f) * dt;
            squash += squashVel * dt;

            float targetLean = grounded && alive ? -Mathf.Clamp(v.x / 8f, -1f, 1f) * maxLean : -Mathf.Clamp(v.x / 10f, -1f, 1f) * maxLean * 0.5f;
            lean = Mathf.Lerp(lean, targetLean, 1f - Mathf.Exp(-10f * dt));

            float sy = 1f + squash, sx = 1f - squash * 0.6f;
            art.localScale = new Vector3(baseScale.x * sx, baseScale.y * sy, baseScale.z);
            // keep the feet planted while the pivot is above them
            art.localPosition += new Vector3(0f, -(1f - sy) * pivotToFeet * baseScale.y, 0f);
            art.localRotation *= Quaternion.Euler(0f, 0f, lean);
            wasGrounded = grounded;
        }
    }
}
