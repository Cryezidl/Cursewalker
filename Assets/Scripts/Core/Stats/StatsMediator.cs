using System.Collections.Generic;
using UnityEngine;

namespace TCT.Core
{
    ///  
    /// Хранит активные модификаторы и применяет их к базовому значению характеристики.
    /// Базовое значение никогда не меняется, поэтому снятый бонус просто перестаёт учитываться.
    ///  
    public class StatsMediator
    {
        private readonly List<StatModifier> modifiers = new();

        public void Add(StatModifier modifier)
        {
            if (modifier == null) return;
            modifiers.Add(modifier);
        }

        public bool Remove(StatModifier modifier)
        {
            return modifiers.Remove(modifier);
        }

        ///  Снимает все модификаторы, наложенные этим источником. Возвращает, сколько снято. 
        public int RemoveBySource(object source)
        {
            return modifiers.RemoveAll(m => ReferenceEquals(m.Source, source));
        }

        ///  Уменьшает таймеры временных модификаторов и убирает истёкшие. 
        public void Tick(float deltaTime)
        {
            // Идём с конца, чтобы безопасно удалять элементы прямо во время обхода.
            for (int i = modifiers.Count - 1; i >= 0; i--)
            {
                var modifier = modifiers[i];
                if (!modifier.IsTimed) continue;

                modifier.TimeLeft -= deltaTime;
                if (modifier.TimeLeft <= 0f)
                {
                    modifiers.RemoveAt(i);
                }
            }
        }

        ///  
        /// Итог = (база + сумма Flat) * (1 + сумма Percent).
        /// Проценты складываются между собой: +20% и +30% дают +50%, а не +56%.
        /// Обычный цикл без new, поэтому вызов каждый кадр не нагружает сборщик мусора.
        ///  
        public float Apply(StatsType stat, float baseValue)
        {
            float flat = 0f;
            float percent = 0f;

            for (int i = 0; i < modifiers.Count; i++)
            {
                var modifier = modifiers[i];
                if (modifier.Stat != stat) continue;

                if (modifier.Kind == ModifierKind.Flat) flat += modifier.Value;
                else percent += modifier.Value;
            }

            // Множитель не может уйти в минус: три штрафа по -50% не должны дать отрицательную скорость.
            return (baseValue + flat) * Mathf.Max(0f, 1f + percent);
        }
    }
}