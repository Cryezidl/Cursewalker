namespace TCT.Core
{
    public enum ModifierKind
    {
        ///  Прибавляется к базе: +5. 
        Flat,

        ///  Процент от (базы + Flat). Значение 0.2 означает +20%, -0.1 означает -10%. 
        Percent,
    }

   
    /// Один бонус или штраф к характеристике. Это только данные, логики внутри нет.
    /// Итог считает StatsMediator по формуле: (база + сумма Flat) * (1 + сумма Percent).
    
    public sealed class StatModifier
    {
        public readonly StatsType Stat;
        public readonly ModifierKind Kind;
        public readonly float Value;

        ///  
        /// Кто наложил модификатор (например, определение проклятия или его уровня).
        /// По источнику можно снять все модификаторы разом: Stats.RemoveModifiersFrom(source).
        ///  
        public readonly object Source;

        ///  Длительность в секундах. 0 или меньше означает бессрочный модификатор. 
        public readonly float Duration;

        ///  Сколько секунд осталось. Меняет только StatsMediator. 
        public float TimeLeft { get; internal set; }

        public bool IsTimed => Duration > 0f;

        public StatModifier(StatsType stat, ModifierKind kind, float value, object source, float duration = 0f)
        {
            Stat = stat;
            Kind = kind;
            Value = value;
            Source = source;
            Duration = duration;
            TimeLeft = duration;
        }
    }
}