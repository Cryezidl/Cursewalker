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
        public string displayName;
        [TextArea] public string description;
        public ResourceAmount price;
        [Min(1)] public float baseDamage = 40f;
        [Min(0.1f)] public float reach = 1.8f;
        [Min(0.17f)] public float cooldown = 0.36f;
        public ResourceAmount[] killingBlowRewards = System.Array.Empty<ResourceAmount>();
        [Tooltip("Optional outline attached to the weapon socket. Coordinates are in blade lengths.")]
        public Vector2[] bladeOutline = System.Array.Empty<Vector2>();
    }
}
