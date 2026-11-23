using UnityEngine;

namespace TCT.Gameplay
{
    [CreateAssetMenu(menuName = "TCT/Economy/Enemy loot table")]
    public sealed class LootTable : ScriptableObject
    {
        public ResourceAmount[] baseRewards = System.Array.Empty<ResourceAmount>();

        public ResourceWallet Resolve(WeaponDefinition killingWeapon)
        {
            var loot = new ResourceWallet();
            foreach (var item in baseRewards) item.AddTo(loot);
            if (killingWeapon)
                foreach (var item in killingWeapon.killingBlowRewards) item.AddTo(loot);
            return loot;
        }
    }
}
