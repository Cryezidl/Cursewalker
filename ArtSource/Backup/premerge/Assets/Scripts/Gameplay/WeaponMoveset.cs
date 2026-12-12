using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace TCT.Gameplay
{
    [CreateAssetMenu(menuName = "TCT/Combat/Weapon Moveset")]
    public sealed class WeaponMoveset : ScriptableObject
    {
        public AttackMove[] combo = Array.Empty<AttackMove>();
        public AttackMove finisher;
        public AttackMove launcher;
        public AttackMove slam;
        public AttackMove dashStrike;
        public AttackMove hook;
        public AttackMove circleStrike;
    }

    [Serializable]
    public struct AttackMove
    {
        public AnimationClip clip;
        [Min(0f)] public float startup;
        [Min(0.01f)] public float active;
        [Min(0f)] public float recovery;
        [Min(0f)] public float comboLead;
        [Min(0f)] public float cancelDelay;
        [Min(0f)] public float clipImpact;
        [Min(0f)] public float damageScale;
        [Min(0.1f)] public float reachScale;
        [Min(0.1f)] public float height;
        [Min(0f)] public float stepDistance;
        [Min(0.01f)] public float stepTime;
        [Min(0f)] public float enemyKnockback;
        [Min(0f)] public float playerRecoil;
        [Min(0f)] public float hitstop;
        [Min(0f)] public float flashDuration;
        [Min(0f)] public float shakeAmplitude;
        [Min(0f)] public float shakeDuration;
        public Sprite effect;
        public Vector2 effectOffset;
        [Min(0.1f)] public float effectWidth;
        public float effectAngle;
        public bool flipEffectVertically;

        [SerializeField, HideInInspector, FormerlySerializedAs("duration")] private float legacyDuration;
        [SerializeField, HideInInspector, FormerlySerializedAs("impact")] private float legacyImpact;
        [SerializeField, HideInInspector, FormerlySerializedAs("activeUntil")] private float legacyActiveUntil;
        [SerializeField, HideInInspector, FormerlySerializedAs("chainAt")] private float legacyChainAt;

        public float Duration => active > 0f ? startup + active + recovery : legacyDuration;
        public float ContactEnd => startup + active;

        internal AttackMove AtSpeed(float multiplier)
        {
            var scaled = this;
            scaled.startup /= multiplier;
            scaled.active /= multiplier;
            scaled.recovery /= multiplier;
            scaled.comboLead /= multiplier;
            scaled.cancelDelay /= multiplier;
            scaled.stepTime /= multiplier;
            return scaled;
        }

        internal AttackMove WithPhases()
        {
            if (active > 0f || legacyDuration <= 0f) return this;
            var migrated = this;
            migrated.startup = migrated.clipImpact = legacyImpact;
            migrated.active = Mathf.Max(0.01f, legacyActiveUntil - legacyImpact);
            migrated.recovery = Mathf.Max(0f, legacyDuration - migrated.ContactEnd);
            migrated.comboLead = legacyChainAt > 0f ? Mathf.Max(0f, legacyDuration - legacyChainAt) : 0f;
            return migrated;
        }
    }
}
