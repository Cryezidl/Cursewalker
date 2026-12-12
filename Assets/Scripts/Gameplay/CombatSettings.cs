using System;
using UnityEngine;

namespace TCT.Gameplay
{
    internal enum MeleeTargetType { Claw, Fox, Calyptra, Sentinel, Dummy, Boss }

    [Serializable]
    internal struct ImpactProfile
    {
        [Range(0f, 2f)] public float hitstop;
        [Range(0f, 2f)] public float knockback;
        [Range(0f, 2f)] public float recoil;
        [Range(0f, 2f)] public float shake;
        [Range(0f, 1f)] public float flash;

        public ImpactProfile(float hitstop, float knockback, float recoil, float shake, float flash)
        {
            this.hitstop = hitstop;
            this.knockback = knockback;
            this.recoil = recoil;
            this.shake = shake;
            this.flash = flash;
        }
    }

    [Serializable]
    internal sealed class CombatSettings
    {
        [Min(0f)] public float attackBuffer = 0.12f;
        [Min(0f)] public float comboTimeout = 0.4f;
        [Min(0f)] public float specialBuffer = 0.22f;
        [Min(0f)] public float dashReuseDelay = 0.6f;
        [Min(0f)] public float spinReuseDelay = 0.88f;
        [Min(0.01f)] public float dashSpeed = 17.5f;
        [Min(0f)] public float dashTravelDelay = 0.07f;
        [Min(0.02f)] public float dashTravelTime = 0.19f;
        [Min(0.01f)] public float recoilTime = 0.055f;
        [Min(0f)] public float pogoHeight = 0.1f;
        public bool holdHeightDuringAirAttacks = true;
        [Range(1, 3)] public int airAttackLimit = 3;
        [Min(0f)] public float enemyLaunchHeight = 2f;
        [Min(0f)] public float enemyLaunchMinHeight = 0.5f;
        [Min(0.01f)] public float enemyLaunchFalloffDistance = 2f;
        [Min(0f)] public float groundLaunchLevelTolerance = 0.4f;
        [Min(0f)] public float enemySlamSpeed = 13f;
        [Min(0f)] public float enemyBounceHeight = 0.5f;
        [Min(0.01f)] public float enemyKnockbackGravity = 27f;
        [Min(0f)] public float airJuggleHeight = 0.5f;
        [Min(0f)] public float airJuggleHoldTime = 0.22f;
        [Min(0f)] public float rearTolerance = 0.10f;
        [Min(0f)] public float invulnerability = 1f;
        [Min(0f)] public float guardRearTolerance = 0.07f;
        [Min(0f)] public float guardFlashTime = 0.15f;

        [Header("Хук косы")]
        [Min(0)] public int hookMaxTargets = 500;
        [Min(0.1f)] public float hookReach = 4.5f;
        [Min(0.1f)] public float hookHeight = 1.8f;
        [Min(0.1f)] public float hookPullSpeed = 25f;
        [Min(0.1f)] public float hookStopDistance = 1f;
        [Min(0.01f)] public float hookStunDuration = 0.6f;
        [Min(0f)] public float hookReuseDelay = 2.5f;

        [Header("Лечение")]
        [Min(1)] public int healingCapacity = 6;
        [Min(0.01f)] public float healingTickInterval = 0.22f;
        [Min(1f)] public float healingPerTick = 10f;
        [Min(0f)] public float healingCooldown = 4f;

        [Header("Эффекты попадания")]
        public Color enemyFlashColor = new(1f, 0.88f, 0.23f);
        [Min(0f)] public float shakeFrequency = 27f;

        public ImpactProfile claw = new(0.75f, 0.75f, 0.75f, 0.65f, 0.85f);
        public ImpactProfile fox = new(0.5f, 0.9f, 0.5f, 0.45f, 0.75f);
        public ImpactProfile calyptra = new(0.2f, 0.7f, 0.2f, 0.2f, 0.55f);
        public ImpactProfile sentinel = new(1f, 1f, 1f, 1f, 1f);
        public ImpactProfile dummy = new(1f, 1f, 1f, 1f, 1f);

        public float MaxEnemyLaunchHeight => enemyLaunchHeight *
            Mathf.Max(Mathf.Max(claw.knockback, fox.knockback),
                Mathf.Max(Mathf.Max(calyptra.knockback, sentinel.knockback), dummy.knockback));

        public ImpactProfile ImpactFor(MeleeTargetType type) => type switch
        {
            MeleeTargetType.Claw => claw,
            MeleeTargetType.Fox => fox,
            MeleeTargetType.Calyptra => calyptra,
            MeleeTargetType.Sentinel => sentinel,
            MeleeTargetType.Boss => new ImpactProfile(0.65f, 0f, 0.3f, 0.56f, 0.85f),
            _ => dummy
        };
    }
}
