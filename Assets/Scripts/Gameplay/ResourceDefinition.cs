using System;
using UnityEngine;

namespace TCT.Gameplay
{
    [CreateAssetMenu(menuName = "TCT/Economy/Resource")]
    public sealed class ResourceDefinition : ScriptableObject
    {
        public string displayName;
        public Color pickupColor = Color.white;
    }

    [Serializable]
    public struct ResourceAmount
    {
        public ResourceDefinition resource;
        [Min(1)] public int amount;

        public void AddTo(ResourceWallet wallet) => wallet.Add(resource, amount);
    }
}
