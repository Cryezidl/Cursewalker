using System;
using UnityEngine;

namespace TCT.Gameplay
{
    internal enum WeaponAbility { None, DashStrike, Hook }
    internal enum WeaponUpgrade { Damage, CriticalChance, Execution, Loot, Unique, Ability, Tempering }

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
            double price = firstPrice * Math.Pow(priceMultiplierPercent / 100d, level);
            double rounded = Math.Round(price / silverStep, MidpointRounding.AwayFromZero) * silverStep;
            return (int)Math.Min(int.MaxValue, Math.Max(silverStep, rounded));
        }
    }

    internal sealed class WeaponProgression
    {
        public const int RequiredCommonLevels = 6;
        public const float TemperingMultiplier = 1.25f;
        public const float ExecutionHealthThreshold = 0.25f;

        private readonly int[] levels = new int[(int)WeaponUpgrade.Tempering + 1];

        public int[] CaptureLevels() => (int[])levels.Clone();

        public void RestoreLevels(WeaponDefinition weapon, int[] saved)
        {
            Array.Clear(levels, 0, levels.Length);
            if (saved == null) return;
            for (int i = 0; i < Mathf.Min(saved.Length, levels.Length); i++)
                levels[i] = Mathf.Clamp(saved[i], 0, weapon.UpgradeCurve((WeaponUpgrade)i).maxLevel);
        }

        public int Level(WeaponUpgrade upgrade) => levels[(int)upgrade];
        public void Advance(WeaponUpgrade upgrade) => levels[(int)upgrade]++;
        public static bool IsCommon(WeaponUpgrade upgrade) => upgrade >= WeaponUpgrade.Damage && upgrade <= WeaponUpgrade.Loot;
        public int CommonLevels => Level(WeaponUpgrade.Damage) + Level(WeaponUpgrade.CriticalChance) +
            Level(WeaponUpgrade.Execution) + Level(WeaponUpgrade.Loot);
        public bool IsTempered => Level(WeaponUpgrade.Tempering) != 0;
        public bool AbilityUnlocked => Level(WeaponUpgrade.Ability) != 0;

        public bool MeetsPrerequisites(WeaponUpgrade upgrade) => upgrade switch
        {
            WeaponUpgrade.Unique => IsTempered,
            WeaponUpgrade.Tempering => CommonLevels >= RequiredCommonLevels,
            _ => true
        };

        public float Damage(WeaponDefinition weapon, int nextLevel = 0) =>
            weapon.baseDamage * (1f + Bonus(weapon, WeaponUpgrade.Damage, nextLevel)) *
            (IsTempered ? TemperingMultiplier : 1f);

        public float CriticalChance(WeaponDefinition weapon, int nextLevel = 0) =>
            Mathf.Clamp01(Bonus(weapon, WeaponUpgrade.CriticalChance, nextLevel));
        public float CriticalMultiplier(int nextLevel = 0) => 1.5f + 0.1f * (Level(WeaponUpgrade.CriticalChance) + nextLevel);
        public float ExecutionChance(WeaponDefinition weapon, int nextLevel = 0) =>
            Mathf.Clamp01(Bonus(weapon, WeaponUpgrade.Execution, nextLevel));
        public float DoubleSilverChance(WeaponDefinition weapon, int nextLevel = 0) =>
            Mathf.Clamp01(Bonus(weapon, WeaponUpgrade.Loot, nextLevel));
        public float DashDamageMultiplier(WeaponDefinition weapon, int nextLevel = 0) =>
            1f + Bonus(weapon, WeaponUpgrade.Unique, nextLevel);
        public float HarvestMultiplier(WeaponDefinition weapon, int nextLevel = 0) =>
            weapon.harvestMultiplier + (weapon.Ability == WeaponAbility.Hook
                ? Bonus(weapon, WeaponUpgrade.Unique, nextLevel) : 0f);

        private float Bonus(WeaponDefinition weapon, WeaponUpgrade upgrade, int nextLevel) =>
            weapon.UpgradeCurve(upgrade).bonusPerLevel * (Level(upgrade) + nextLevel);
    }
}
