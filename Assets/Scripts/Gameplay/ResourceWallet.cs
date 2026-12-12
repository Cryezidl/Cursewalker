using System;
using System.Collections.Generic;
using System.Linq;

namespace TCT.Gameplay
{
    public sealed class ResourceWallet
    {
        private readonly Dictionary<ResourceDefinition, int> amounts = new();
        public IEnumerable<KeyValuePair<ResourceDefinition, int>> Entries => amounts;
        public int Count(ResourceDefinition resource) => resource && amounts.TryGetValue(resource, out int n) ? n : 0;

        public void Add(ResourceDefinition resource, int amount)
        {
            if (resource && amount > 0) amounts[resource] = checked(Count(resource) + amount);
        }

        public bool TryPay(ResourceAmount cost)
        {
            if (!cost.resource || cost.amount <= 0 || Count(cost.resource) < cost.amount) return false;
            amounts[cost.resource] -= cost.amount;
            return true;
        }

        public void DepositInto(ResourceWallet bank)
        {
            if (bank == this) return;
            foreach (var item in amounts) bank.Add(item.Key, item.Value);
            Clear();
        }

        public ResourceWallet RemoveFraction(float fraction)
        {
            var removed = new ResourceWallet();
            fraction = UnityEngine.Mathf.Clamp01(fraction);
            foreach (var resource in new List<ResourceDefinition>(amounts.Keys))
            {
                int count = UnityEngine.Mathf.CeilToInt(amounts[resource] * fraction);
                amounts[resource] -= count;
                removed.Add(resource, count);
            }
            return removed;
        }

        internal ResourceSave[] Capture() => amounts.Select(item => new ResourceSave
        {
            resource = item.Key.name,
            amount = item.Value
        }).ToArray();

        internal void Restore(ResourceSave[] saved, ResourceDefinition[] resources)
        {
            Clear();
            if (saved == null) return;
            foreach (var item in saved)
            {
                var resource = Array.Find(resources, candidate => candidate && candidate.name == item.resource);
                if (resource && item.amount > 0) amounts[resource] = Math.Min(item.amount, int.MaxValue / 4);
            }
        }

        public void Clear() => amounts.Clear();
    }
}
