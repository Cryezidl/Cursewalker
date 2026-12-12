using UnityEngine;

namespace TCT.Gameplay
{
    internal readonly struct MeleeHit
    {
        public readonly float Damage, Knockback, FlashDuration, FlashStrength;
        public readonly Vector2 Direction;
        public readonly KillingBlow Loot;
        public readonly Color FlashColor;
        public readonly VerticalKnockback VerticalKnockback;

        public MeleeHit(float damage, Vector2 direction, KillingBlow loot, float knockback,
            float flashDuration, float flashStrength, Color flashColor, VerticalKnockback verticalKnockback)
        {
            Damage = damage;
            Direction = direction;
            Loot = loot;
            Knockback = knockback;
            FlashDuration = flashDuration;
            FlashStrength = flashStrength;
            FlashColor = flashColor;
            VerticalKnockback = verticalKnockback;
        }
    }

    internal interface IMeleeTarget
    {
        bool IsAlive { get; }
        float ExecutableHealth { get; }
        bool IsInVerticalKnockback { get; }
        bool IsAirborne { get; }
        MeleeTargetType TargetType { get; }
        void Hit(MeleeHit hit);
    }
}
