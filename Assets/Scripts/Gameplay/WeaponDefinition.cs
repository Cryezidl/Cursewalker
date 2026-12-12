using UnityEngine;

namespace TCT.Gameplay
{
    [CreateAssetMenu(menuName = "TCT/Equipment/Weapon")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [System.Serializable]
        private struct PoseOverride
        {
            public AnimationClip original;
            public AnimationClip replacement;
        }
        [SerializeField] private PoseOverride[] poseOverrides = System.Array.Empty<PoseOverride>();
        public AnimationClip attackClip;
        public WeaponMoveset moveset;

        public AnimationClip ResolvePose(AnimationClip original)
        {
            foreach (var pose in poseOverrides)
                if (pose.original == original && pose.replacement) return pose.replacement;
            return original;
        }
        [Tooltip("Blade contact segment relative to the fighter, facing right. Equal points use the default reach.")]
        public Vector2 edgeStart, edgeEnd;

        public bool TouchesEdge(Vector2 origin, int facing, Bounds target)
        {
            Vector2 start = origin + new Vector2(edgeStart.x * facing, edgeStart.y);
            Vector2 end = origin + new Vector2(edgeEnd.x * facing, edgeEnd.y);
            Vector2 segment = end - start;
            var from = new Vector3(start.x, start.y, target.center.z);
            return target.Contains(from) ||
                (target.IntersectRay(new Ray(from, segment.normalized), out float distance) && distance <= segment.magnitude);
        }
        public Texture2D inventoryIcon;
        public string displayName;
        [TextArea] public string description;
        public ResourceAmount price;

        [Header("Прокачка")]
        [SerializeField] private WeaponUpgradeCurve damageUpgrade = new(300, 150, 10, 0.10f);
        [SerializeField] private WeaponUpgradeCurve critUpgrade = new(400, 150, 10, 0.05f);
        [SerializeField] private WeaponUpgradeCurve executionUpgrade = new(700, 180, 5, 0.08f);
        [SerializeField] private WeaponUpgradeCurve lootUpgrade = new(500, 170, 5, 0.08f);
        [SerializeField, Min(1)] private int uniquePrice = 800;
        [SerializeField, Min(1)] private int temperingPrice = 2000;
        [SerializeField] private WeaponAbility ability;
        [SerializeField, Min(1)] private int abilityPrice = 1000;

        internal WeaponAbility Ability => ability;
        internal WeaponUpgradeCurve UpgradeCurve(WeaponUpgrade upgrade) => upgrade switch
        {
            WeaponUpgrade.Damage => damageUpgrade,
            WeaponUpgrade.CriticalChance => critUpgrade,
            WeaponUpgrade.Execution => executionUpgrade,
            WeaponUpgrade.Loot => lootUpgrade,
            WeaponUpgrade.Unique when ability == WeaponAbility.DashStrike => new(uniquePrice, 180, 5, 0.15f),
            WeaponUpgrade.Unique when ability == WeaponAbility.Hook => new(uniquePrice, 180, 5, 0.10f),
            WeaponUpgrade.Tempering => new(temperingPrice, 100, 1, 0f),
            WeaponUpgrade.Ability when ability != WeaponAbility.None => new(abilityPrice, 100, 1, 0f),
            _ => default
        };

        [Min(1)] public float baseDamage = 40f;
        [Min(0.1f)] public float reach = 1.8f;
        [Min(0.17f)] public float cooldown = 0.36f;
        public float FirstStrikeDuration => moveset && moveset.combo.Length > 0 ? moveset.combo[0].Duration : cooldown;
        public ResourceDefinition harvestResource;
        [Min(1f)] public float harvestMultiplier = 1f;
        public ResourceAmount[] killingBlowRewards = System.Array.Empty<ResourceAmount>();
        [Tooltip("Optional outline attached to the weapon socket. Coordinates are in blade lengths.")]
        public Vector2[] bladeOutline = System.Array.Empty<Vector2>();
    }
}
