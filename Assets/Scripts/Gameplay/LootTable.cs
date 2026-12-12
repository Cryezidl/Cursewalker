using UnityEngine;

namespace TCT.Gameplay
{
    internal readonly struct KillingBlow
    {
        public readonly WeaponDefinition Weapon;
        public readonly ResourceDefinition Silver;
        public readonly float DoubleSilverChance, HarvestMultiplier;

        public KillingBlow(WeaponDefinition weapon, float harvestMultiplier, ResourceDefinition silver = null,
            float doubleSilverChance = 0f)
        {
            Weapon = weapon;
            HarvestMultiplier = harvestMultiplier;
            Silver = silver;
            DoubleSilverChance = doubleSilverChance;
        }
    }

    [CreateAssetMenu(menuName = "TCT/Economy/Enemy loot table")]
    public sealed class LootTable : ScriptableObject
    {
        public ResourceAmount[] baseRewards = System.Array.Empty<ResourceAmount>();

        public ResourceWallet Resolve(WeaponDefinition killingWeapon) =>
            Resolve(killingWeapon ? new KillingBlow(killingWeapon, killingWeapon.harvestMultiplier) : default);

        internal ResourceWallet Resolve(KillingBlow killingBlow)
        {
            var loot = new ResourceWallet();
            foreach (var item in baseRewards) item.AddTo(loot);
            if (!killingBlow.Weapon) return loot;

            var harvest = killingBlow.Weapon.harvestResource;
            int baseAmount = loot.Count(harvest);
            if (baseAmount > 0 && killingBlow.HarvestMultiplier > 1f)
                loot.Add(harvest, (int)System.Math.Ceiling(baseAmount * (decimal)killingBlow.HarvestMultiplier) - baseAmount);

            foreach (var item in killingBlow.Weapon.killingBlowRewards) item.AddTo(loot);

            int silver = loot.Count(killingBlow.Silver);
            if (silver > 0 && killingBlow.DoubleSilverChance > 0f &&
                (killingBlow.DoubleSilverChance >= 1f || Random.value < killingBlow.DoubleSilverChance))
                loot.Add(killingBlow.Silver, silver);

            return loot;
        }
    }
}
