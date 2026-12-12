using UnityEngine;

namespace TCT.Gameplay
{
    internal struct VerticalKnockback
    {
        private float velocity;
        private float gravity;
        private float bounceSpeed;
        private float apexHoldRemaining;

        public bool IsActive => gravity > 0f;

        public static VerticalKnockback FromLaunch(float targetHeightAboveHero, float scale, CombatSettings settings)
        {
            float distance = Mathf.Max(0.01f, settings.enemyLaunchFalloffDistance);
            float minHeight = Mathf.Min(settings.enemyLaunchHeight, settings.enemyLaunchMinHeight);
            float rise = Mathf.Lerp(settings.enemyLaunchHeight, minHeight, targetHeightAboveHero / distance);
            return Lift(rise * scale, 0f, settings);
        }

        public static VerticalKnockback FromSlam(float scale, CombatSettings settings)
        {
            float speed = settings.enemySlamSpeed * scale;
            if (speed <= 0f) return default;

            float acceleration = Mathf.Max(0.01f, settings.enemyKnockbackGravity);
            return new VerticalKnockback
            {
                velocity = -speed,
                gravity = acceleration,
                bounceSpeed = Mathf.Sqrt(2f * acceleration * settings.enemyBounceHeight * scale)
            };
        }

        public static VerticalKnockback FromAirCombo(float rise, CombatSettings settings) =>
            Lift(rise, settings.airJuggleHoldTime, settings);

        private static VerticalKnockback Lift(float rise, float holdTime, CombatSettings settings)
        {
            if (rise <= 0f && holdTime <= 0f) return default;

            float acceleration = Mathf.Max(0.01f, settings.enemyKnockbackGravity);
            return new VerticalKnockback
            {
                velocity = Mathf.Sqrt(2f * acceleration * rise),
                gravity = acceleration,
                apexHoldRemaining = holdTime
            };
        }

        public float Advance(float height, float floor, float ceiling, float dt)
        {
            if (dt <= 0f) return height;

            if (apexHoldRemaining > 0f && velocity >= 0f && velocity <= gravity * dt)
            {
                float timeToApex = velocity / gravity;
                float apex = height + 0.5f * velocity * timeToApex;
                height = Mathf.Min(apex, Mathf.Max(height, ceiling));
                velocity = 0f;

                float held = Mathf.Min(apexHoldRemaining, dt - timeToApex);
                apexHoldRemaining -= held;
                dt -= timeToApex + held;
                if (dt <= 0f) return height;
            }

            float next = height + (velocity - 0.5f * gravity * dt) * dt;
            velocity -= gravity * dt;

            if (next > height && next >= ceiling)
            {
                velocity = 0f;
                return Mathf.Max(height, ceiling);
            }
            if (next > floor || (next > height && velocity > 0f)) return next;

            if (bounceSpeed > 0f)
            {
                velocity = bounceSpeed;
                bounceSpeed = 0f;
            }
            else this = default;
            return floor;
        }
    }
}
