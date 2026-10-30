using System;
using System.Collections.Generic;
using UnityEngine;

namespace TCT.Core
{
    [Serializable]
    public struct StatEntry
    {
        public StatsType Stat;
        public float Value;
    }

    ///  
    /// Набор базовых характеристик (ассет). Создаётся через ПКМ в Project:
    /// Create -> TCT -> Stats -> Stat Block.
    /// Один ассет можно назначить многим существам. Менять значения в рантайме нельзя:
    /// Entity копирует их в свой Stats при старте.
    ///  
    [CreateAssetMenu(fileName = "StatBlock", menuName = "TCT/Stats/Stat Block")]
    public class StatBlock : ScriptableObject
    {
        [SerializeField] private List<StatEntry> entries = new();

        public IReadOnlyList<StatEntry> Entries => entries;

        // Вызывается Unity в редакторе при каждом изменении ассета в Inspector.
        private void OnValidate()
        {
            var seen = new HashSet<StatsType>();
            foreach (var entry in entries)
            {
                if (!seen.Add(entry.Stat))
                {
                    Debug.LogWarning($"{name}: stat {entry.Stat} is listed more than once. The last value wins.", this);
                }
            }
        }
    }
}