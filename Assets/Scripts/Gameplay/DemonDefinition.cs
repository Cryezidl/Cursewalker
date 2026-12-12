using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TCT.Gameplay
{
    [CreateAssetMenu(menuName = "TCT/Demons/Demon")]
    public sealed class DemonDefinition : ScriptableObject
    {
        public string displayName;
        [TextArea] public string description;
        public Texture2D portrait;
        public MemoryDefinition unlockMemory;
        public string[] spokenLines = Array.Empty<string>();
        public Upgrade[] upgrades = Array.Empty<Upgrade>();

        [Serializable]
        public sealed class Upgrade
        {
            [Tooltip("Unique ID within this demon. Prerequisites refer to these IDs.")]
            public string id;
            public string displayName;
            [TextArea] public string description;
            [Tooltip("Normalized tree position, measured from the top left.")]
            public Vector2 position = new(0.5f, 0.5f);
            public Texture2D icon;
            public string[] prerequisites = Array.Empty<string>();
            public ResourceAmount cost;
        }

        public Upgrade FindUpgrade(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            foreach (var upgrade in upgrades)
                if (upgrade != null && upgrade.id == id) return upgrade;
            return null;
        }
    }

    internal sealed class DemonProgression
    {
        private readonly HashSet<(DemonDefinition demon, string id)> unlocked = new();

        public bool IsUnlocked(DemonDefinition demon, string id) => unlocked.Contains((demon, id));

        public bool MeetsPrerequisites(DemonDefinition demon, DemonDefinition.Upgrade upgrade)
        {
            if (upgrade == null || demon.FindUpgrade(upgrade.id) != upgrade) return false;
            foreach (string prerequisite in upgrade.prerequisites)
                if (!IsUnlocked(demon, prerequisite)) return false;
            return true;
        }

        public bool TryUnlock(DemoExpedition expedition, DemonDefinition demon, DemonDefinition.Upgrade upgrade)
        {
            if (!MeetsPrerequisites(demon, upgrade) || IsUnlocked(demon, upgrade.id) ||
                !expedition.TrySpend(upgrade.cost))
                return false;
            return unlocked.Add((demon, upgrade.id));
        }

        internal DemonNodeSave[] Capture() => unlocked.Select(entry => new DemonNodeSave
        {
            demon = entry.demon.name,
            node = entry.id
        }).ToArray();

        internal void RestoreNode(DemonDefinition demon, string id) => unlocked.Add((demon, id));

        public void Clear() => unlocked.Clear();
    }
}
