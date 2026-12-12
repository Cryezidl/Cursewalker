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
        [Header("Скорость движения")]
        [Tooltip("Эталонная дистанция в юнитах (примерно ширина типовой комнаты).")]
        [Min(1f)] public float referenceDistance = 20f;

        [Tooltip("За сколько секунд эту дистанцию надо пройти по земле. Отсюда считается макс. скорость.")]
        [Min(0.1f)] public float crossTime = 2.6666667f;

        [Tooltip("Время разгона с нуля до максимальной скорости на земле.")]
        [Min(0.01f)] public float accelerationTime = 0.08f;

        [Tooltip("Время разгона с нуля до максимальной скорости в воздухе.")]
        [Min(0.01f)] public float airAccelerationTime = 0.1f;

        [Tooltip("Время остановки с максимальной скорости. Меньше разгона, чтобы персонаж не скользил.")]
        [Min(0.01f)] public float decelerationTime = 0.06f;

        [Tooltip("Время торможения с полной скорости до нуля перед разгоном в обратную сторону.")]
        [Min(0.01f)] public float turnTime = 0.04f;

        [Tooltip("Множитель торможения в воздухе, в том числе перед разворотом.")]
        [Range(0f, 1f)] public float airControl = 0.8f;
        [Tooltip("Доля наземной скорости при движении в воздухе.")]
        [Range(0f, 1f)] public float airSpeedMultiplier = 0.78f;
        [Tooltip("Доля обычной наземной скорости при удержании высоты во время атаки.")]
        [Range(0f, 1f)] public float airAttackSpeedMultiplier = 0.18666667f;

        [Tooltip("Доля максимальной скорости при удержании блока.")]
        [Range(0.01f, 1f)] public float guardSpeedMultiplier = 0.35333333f;

        [Tooltip("Минимальное отклонение оси движения, которое учитывает контроллер.")]
        [Range(0f, 0.99f)] public float moveDeadzone = 0.01f;

        [Header("Прыжок: задаём высоту и время подъёма")]
        [Tooltip("Высота прыжка в юнитах.")]
        [Min(0.1f)] public float jumpHeight = 3f;

        [Tooltip("Базовое время подъёма без учёта замедления у вершины.")]
        [Min(0.05f)] public float riseTime = 0.41f;

        [Tooltip("Высота второго прыжка относительно первого.")]
        [Range(0.1f, 1f)] public float airJumpHeightScale = 0.7f;

        [Tooltip("Множитель гравитации у верхней точки прыжка.")]
        [Range(0.1f, 1f)] public float apexGravityMultiplier = 0.7f;

        [Tooltip("До какой вертикальной скорости действует плавный переход у верхней точки, юниты в секунду.")]
        [Min(0.1f)] public float apexSpeed = 2f;

        [Tooltip("Во сколько раз сильнее гравитация при падении. Делает падение «тяжелее» подъёма.")]
        [Min(1f)] public float fallGravityMultiplier = 1.65f;

        [Tooltip("Во сколько раз сильнее гравитация, если отпустить кнопку прыжка на подъёме. Даёт короткий прыжок.")]
        [Min(1f)] public float jumpCutMultiplier = 2.8f;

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
                $"Макс. скорость: {maxSpeed:F2} юн/с\n" +
                $"Ускорение на земле: {maxSpeed / accelerationTime:F1} юн/с², в воздухе: {maxSpeed * airSpeedMultiplier / airAccelerationTime:F1} юн/с²\n" +
                $"Дистанция разгона: {maxSpeed * accelerationTime / 2f:F2} юн\n" +
                $"Гравитация: {gravity:F1} юн/с²\n" +
                $"Скорость отрыва: {jumpVelocity:F1} юн/с\n" +
                $"Базовая оценка без apex hang: {airTime:F2} с в воздухе, дальность {maxSpeed * airSpeedMultiplier * airTime:F1} юн";
        }
    }
}
