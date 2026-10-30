using System.Collections.Generic;
using UnityEngine;

namespace TCT.Core
{
    ///  
    /// Характеристики одного существа: базовые значения плюс модификаторы поверх них.
    /// Базу задаёт StatBlock при старте. Меняется она только через SetBase,
    /// а все баффы, проклятия и т. п. накладываются как StatModifier.
    ///  
    public class Stats
    {
        private readonly Dictionary<StatsType, float> baseValues = new();

        public StatsMediator Mediator { get; } = new();

        public bool Has(StatsType stat) => baseValues.ContainsKey(stat);

        ///  Базовое значение без модификаторов. 0, если стат не задан. 
        public float GetBase(StatsType stat)
        {
            return baseValues.TryGetValue(stat, out var value) ? value : 0f;
        }

        ///  Итоговое значение с учётом всех активных модификаторов. 
        public float Get(StatsType stat)
        {
            if (!baseValues.TryGetValue(stat, out var baseValue))
            {
                Debug.LogError($"Stat {stat} is not defined. Add it to the entity's StatBlock.");
                return 0f;
            }

            return Mediator.Apply(stat, baseValue);
        }

        public void SetBase(StatsType stat, float value)
        {
            baseValues[stat] = value;
        }

        ///  Копирует значения из ассета. Сам ассет дальше не используется, поэтому он не портится в рантайме. 
        public void LoadFrom(StatBlock block)
        {
            baseValues.Clear();
            foreach (var entry in block.Entries)
            {
                baseValues[entry.Stat] = entry.Value;
            }
        }

        public void AddModifier(StatModifier modifier) => Mediator.Add(modifier);

        public void RemoveModifier(StatModifier modifier) => Mediator.Remove(modifier);

        public void RemoveModifiersFrom(object source) => Mediator.RemoveBySource(source);

        ///  Вызывается раз в кадр владельцем (Entity), чтобы истекали временные модификаторы. 
        public void Tick(float deltaTime) => Mediator.Tick(deltaTime);
    }
}