using System;
using System.Collections.Generic;
using UnityEngine;

namespace TCT.Core
{
    ///  
    /// Маркер для событий. Событие это struct с данными, реализующий этот интерфейс:
    /// <code>
    /// public readonly struct EntityDied : IEvent
    /// {
    ///     public readonly Entity Entity;
    ///     public EntityDied(Entity entity) { Entity = entity; }
    /// }
    /// </code>
    /// Структура, а не класс, чтобы отправка события не создавала мусор для сборщика.
    ///  
    public interface IEvent { }

    ///  
    /// Шина событий: отправитель и слушатели не знают друг о друге.
    /// Для каждого типа события существует своя отдельная шина.
    /// <code>
    /// EventBus&lt;EntityDied&gt;.Subscribe(OnEntityDied);     // обычно в OnEnable
    /// EventBus&lt;EntityDied&gt;.Unsubscribe(OnEntityDied);   // обязательно в OnDisable
    /// EventBus&lt;EntityDied&gt;.Raise(new EntityDied(this)); // отправка
    /// </code>
    /// Правило: подписался в OnEnable, отписался в OnDisable. Иначе уничтоженный объект
    /// останется в списке слушателей, и при следующем событии Unity выдаст MissingReferenceException.
    ///  
    public static class EventBus<T> where T : struct, IEvent
    {
        private static readonly List<Action<T>> listeners = new();

        // Нужны, чтобы слушатель мог безопасно отписаться (или подписать кого-то) прямо во время обработки события.
        private static int raiseDepth;
        private static bool needsCleanup;

        static EventBus()
        {
            // Регистрируем очистку, чтобы подписки не переживали выход из Play Mode.
            EventBusRegistry.Register(Clear);
        }

        public static void Subscribe(Action<T> listener)
        {
            if (listener == null || listeners.Contains(listener)) return;
            listeners.Add(listener);
        }

        public static void Unsubscribe(Action<T> listener)
        {
            int index = listeners.IndexOf(listener);
            if (index < 0) return;

            if (raiseDepth > 0)
            {
                // Идёт рассылка: список трогать нельзя, иначе собьётся обход. Помечаем и уберём после.
                listeners[index] = null;
                needsCleanup = true;
            }
            else
            {
                listeners.RemoveAt(index);
            }
        }

        public static void Raise(T evt)
        {
            raiseDepth++;

            // Количество фиксируем заранее: кто подписался во время рассылки, получит уже следующее событие.
            int count = listeners.Count;

            for (int i = 0; i < count; i++)
            {
                try
                {
                    listeners[i]?.Invoke(evt);
                }
                catch (Exception exception)
                {
                    // Ошибка одного слушателя не должна оборвать рассылку остальным.
                    Debug.LogException(exception);
                }
            }

            raiseDepth--;

            if (raiseDepth == 0 && needsCleanup)
            {
                listeners.RemoveAll(listener => listener == null);
                needsCleanup = false;
            }
        }

        public static void Clear()
        {
            listeners.Clear();
            needsCleanup = false;
        }
    }

    ///  
    /// Очищает все шины при запуске Play Mode. Если в Unity отключена перезагрузка домена
    /// (Project Settings -> Editor -> Enter Play Mode Options), статические данные живут между запусками,
    /// и без этого подписки от прошлого запуска остались бы в списках.
    ///  
    internal static class EventBusRegistry
    {
        private static readonly List<Action> clearActions = new();

        public static void Register(Action clear)
        {
            clearActions.Add(clear);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearAll()
        {
            foreach (var clear in clearActions)
            {
                clear();
            }
        }
    }
}