using System;
using UnityEngine;

namespace TCT.Gameplay
{
    internal enum WeaponAbility { None, DashStrike, Hook }
    internal enum WeaponUpgrade { Damage, AttackSpeed, CriticalChance, Ability }

    [Serializable]
    internal struct WeaponUpgradeCurve
    {
        [Min(1)] public int firstPrice;
        [Min(100), Tooltip("Цена следующего уровня в процентах от предыдущей, до округления.")]
        public int priceMultiplierPercent;
        [Min(1)] public int maxLevel;
        [Min(0f)] public float bonusPerLevel;

        public WeaponUpgradeCurve(int firstPrice, int priceMultiplierPercent, int maxLevel, float bonusPerLevel)
        {
            this.firstPrice = firstPrice;
            this.priceMultiplierPercent = priceMultiplierPercent;
            this.maxLevel = maxLevel;
            this.bonusPerLevel = bonusPerLevel;
        }

        public int PriceAt(int level)
        {
            const int silverStep = 25;
            int basePrice = Math.Max(1, firstPrice);
            if (level <= 0 || priceMultiplierPercent <= 100) return basePrice;

            double price = basePrice * Math.Pow(priceMultiplierPercent / 100d, level);
            double rounded = Math.Round(price / silverStep, MidpointRounding.AwayFromZero) * silverStep;
            return (int)Math.Min(int.MaxValue, Math.Max(basePrice, rounded));
        }
    }

    internal sealed class WeaponProgression
    {
        public const float CriticalMultiplier = 1.5f;

        private readonly int[] levels = new int[(int)WeaponUpgrade.Ability + 1];

        public int Level(WeaponUpgrade upgrade) => levels[(int)upgrade];
        public void Advance(WeaponUpgrade upgrade) => levels[(int)upgrade]++;

        public float Damage(WeaponDefinition weapon) =>
            weapon.baseDamage * (1f + Bonus(weapon, WeaponUpgrade.Damage));

        public float AttackSpeed(WeaponDefinition weapon) => 1f + Bonus(weapon, WeaponUpgrade.AttackSpeed);
        public float CriticalChance(WeaponDefinition weapon) => Mathf.Clamp01(Bonus(weapon, WeaponUpgrade.CriticalChance));
        public bool AbilityUnlocked => Level(WeaponUpgrade.Ability) != 0;

        private float Bonus(WeaponDefinition weapon, WeaponUpgrade upgrade) =>
            weapon.UpgradeCurve(upgrade).bonusPerLevel * Level(upgrade);
    }
}
