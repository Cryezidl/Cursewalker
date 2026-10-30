using System;
using UnityEngine;

namespace TCT.Core
{
    ///  
    /// Служебный компонент. ComponentPool сам добавляет его на каждый создаваемый объект,
    /// чтобы объект мог вернуть себя в пул, не зная, какому пулу принадлежит.
    /// Напрямую его использовать не нужно: вызывай this.ReturnToPool().
    ///  
    public sealed class PooledObject : MonoBehaviour
    {
        private Action release;

        internal bool IsBound => release != null;

        internal void Bind(Action releaseAction)
        {
            release = releaseAction;
        }

        internal void Release()
        {
            release?.Invoke();
        }
    }

    public static class PoolExtensions
    {
        ///  
        /// Возвращает объект в пул. Если объект создан не пулом (например, поставлен в сцене вручную),
        /// он просто уничтожается, так что один и тот же код работает в обоих случаях.
        /// Использование: this.ReturnToPool();
        ///  
        public static void ReturnToPool(this Component component)
        {
            if (component.TryGetComponent(out PooledObject pooled) && pooled.IsBound)
            {
                pooled.Release();
            }
            else
            {
                UnityEngine.Object.Destroy(component.gameObject);
            }
        }
    }
}