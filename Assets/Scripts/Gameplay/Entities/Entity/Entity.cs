using TCT.Core;
using UnityEngine;

namespace TCT.Gameplay
{
    ///  
    /// Основа любого живого существа: игрока, врага, босса.
    /// Отвечает только за характеристики. Про ввод, движение и ИИ не знает.
    ///  
    public abstract class Entity : MonoBehaviour
    {
        [Tooltip("Базовые характеристики этого существа. Ассет: Create -> TCT -> Stats -> Stat Block")]
        [SerializeField] private StatBlock baseStats;

        public Stats Stats { get; private set; }

        protected virtual void Awake()
        {
            Stats = new Stats();

            if (baseStats != null)
            {
                Stats.LoadFrom(baseStats);
            }
            else
            {
                Debug.LogWarning($"{name}: StatBlock is not assigned. All stats will be undefined.", this);
            }
        }

        // virtual, чтобы наследники делали override и вызывали base.Update().
        // Если в наследнике просто написать private void Update(), он скроет этот метод,
        // и таймеры модификаторов перестанут идти.
        protected virtual void Update()
        {
            Stats.Tick(Time.deltaTime);
        }
    }
}