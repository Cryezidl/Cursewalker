using UnityEngine;

namespace TCT.Gameplay
{
    ///  
    /// Настройки движения в «дизайнерских» единицах: секунды и юниты, а не абстрактные коэффициенты.
    /// Скорость и гравитация считаются из них. Создаётся через ПКМ в Project:
    /// Create -> TCT -> Movement -> Movement Config.
    ///  
    [CreateAssetMenu(fileName = "MovementConfig", menuName = "TCT/Movement/Movement Config")]
    public class MovementConfig : ScriptableObject
    {
        [Header("Бег: задаём «за сколько секунд пересечь комнату»")]
        [Tooltip("Эталонная дистанция в юнитах (примерно ширина типовой комнаты).")]
        [Min(1f)] public float referenceDistance = 20f;

        [Tooltip("За сколько секунд эту дистанцию надо пройти обычным шагом. Отсюда считается макс. скорость.")]
        [Min(0.1f)] public float crossTime = 4f;

        [Tooltip("Время разгона с нуля до максимальной скорости.")]
        [Min(0.01f)] public float accelerationTime = 0.12f;

        [Tooltip("Время остановки с максимальной скорости. Меньше разгона, чтобы персонаж не скользил.")]
        [Min(0.01f)] public float decelerationTime = 0.06f;

        [Tooltip("Время разворота (когда жмёшь в сторону, противоположную движению).")]
        [Min(0.01f)] public float turnTime = 0.08f;

        [Tooltip("Множитель управляемости в воздухе. 1 = как на земле, 0 = никакого управления.")]
        [Range(0f, 1f)] public float airControl = 0.6f;

        [Tooltip("Во сколько раз быстрее максимальная скорость при зажатом Run.")]
        [Min(1f)] public float runMultiplier = 1.5f;

        [Header("Прыжок: задаём высоту и время подъёма")]
        [Tooltip("Высота прыжка в юнитах.")]
        [Min(0.1f)] public float jumpHeight = 3f;

        [Tooltip("Сколько секунд персонаж летит вверх до верхней точки (при зажатой кнопке).")]
        [Min(0.05f)] public float riseTime = 0.4f;

        [Tooltip("Во сколько раз сильнее гравитация при падении. Делает падение «тяжелее» подъёма.")]
        [Min(1f)] public float fallGravityMultiplier = 1.5f;

        [Tooltip("Во сколько раз сильнее гравитация, если отпустить кнопку прыжка на подъёме. Даёт короткий прыжок.")]
        [Min(1f)] public float jumpCutMultiplier = 3f;

        [Tooltip("Предельная скорость падения, юниты в секунду.")]
        [Min(1f)] public float maxFallSpeed = 25f;

        [Header("Удобство управления")]
        [Tooltip("Сколько секунд после схода с края ещё можно прыгнуть (coyote time).")]
        [Min(0f)] public float coyoteTime = 0.1f;

        [Tooltip("Сколько секунд запоминается нажатие прыжка в воздухе перед приземлением (jump buffering).")]
        [Min(0f)] public float jumpBufferTime = 0.1f;

        [Header("Расчётные значения (только для просмотра)")]
        [Tooltip("Пересчитывается автоматически. Любые правки здесь будут перезаписаны.")]
        [SerializeField, TextArea(6, 10)] private string derivedValues;

        ///  Максимальная скорость обычного бега, юниты в секунду. 
        public float MaxSpeed => referenceDistance / crossTime;

        // OnValidate вызывается Unity в редакторе при каждой правке значений в Inspector.
        private void OnValidate()
        {
            float maxSpeed = MaxSpeed;
            float gravity = 2f * jumpHeight / (riseTime * riseTime);
            float jumpVelocity = 2f * jumpHeight / riseTime;
            float fallTime = Mathf.Sqrt(2f * jumpHeight / (gravity * fallGravityMultiplier));
            float airTime = riseTime + fallTime;

            derivedValues =
                $"Макс. скорость: {maxSpeed:F2} юн/с (с Run: {maxSpeed * runMultiplier:F2})\n" +
                $"Ускорение: {maxSpeed / accelerationTime:F1} юн/с²\n" +
                $"Дистанция разгона: {maxSpeed * accelerationTime / 2f:F2} юн\n" +
                $"Гравитация: {gravity:F1} юн/с²\n" +
                $"Скорость отрыва: {jumpVelocity:F1} юн/с\n" +
                $"Время в воздухе: {airTime:F2} с, дальность прыжка на бегу: {maxSpeed * airTime:F1} юн";
        }
    }
}