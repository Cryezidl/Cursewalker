using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace TCT.Core
{
    ///  
    /// Пул объектов одного префаба. Тонкая обёртка над встроенным ObjectPool.
    /// Пул принадлежит тому, кто спавнит (спавнер врагов, оружие), а не живёт глобально:
    /// <code>
    /// pool = new ComponentPool&lt;Projectile&gt;(projectilePrefab, prewarm: 10);
    /// var projectile = pool.Get(muzzle.position, muzzle.rotation);   // взять
    /// projectile.ReturnToPool();                                      // вернуть (вызывает сам снаряд)
    /// pool.Dispose();                                                 // в OnDestroy владельца
    /// </code>
    ///  
    public class ComponentPool<T> : IDisposable where T : Component
    {
        private readonly T prefab;
        private readonly Transform container;
        private readonly bool ownsContainer;
        private readonly ObjectPool<T> pool;

        // Позиция передаётся через поля, чтобы поставить объект на место ДО включения.
        // Тогда в OnEnable объекта уже правильная позиция, а не позиция из прошлой жизни.
        private Vector3 nextPosition;
        private Quaternion nextRotation = Quaternion.identity;

        public int CountActive => pool.CountActive;
        public int CountInactive => pool.CountInactive;

        /// <param name="prefab">Префаб, из которого создаются объекты.</param>
        /// <param name="container">Родитель для объектов в иерархии. Если null, пул создаст свой пустой объект.</param>
        /// <param name="prewarm">Сколько объектов создать заранее, чтобы не было подтормаживания в бою.</param>
        /// <param name="maxSize">Сколько выключенных объектов хранить. Лишние при возврате уничтожаются.</param>
        public ComponentPool(T prefab, Transform container = null, int prewarm = 0, int maxSize = 64)
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));
            this.prefab = prefab;

            if (container == null)
            {
                container = new GameObject($"Pool: {prefab.name}").transform;
                ownsContainer = true;
            }
            this.container = container;

            maxSize = Mathf.Max(maxSize, prewarm);

            pool = new ObjectPool<T>(
                createFunc: Create,
                actionOnGet: OnGet,
                actionOnRelease: OnRelease,
                actionOnDestroy: OnDestroyItem,
                collectionCheck: true, // в редакторе ловит двойной возврат одного объекта
                defaultCapacity: Mathf.Max(prewarm, 1),
                maxSize: maxSize);

            Prewarm(prewarm);
        }

        public T Get(Vector3 position)
        {
            return Get(position, Quaternion.identity);
        }

        public T Get(Vector3 position, Quaternion rotation)
        {
            nextPosition = position;
            nextRotation = rotation;

            T item = pool.Get();

            if (item.TryGetComponent(out IPoolable poolable))
            {
                poolable.OnSpawn();
            }

            return item;
        }

        public void Release(T item)
        {
            if (!item) return; // объект уже уничтожен (например, при выгрузке сцены)

            if (item.TryGetComponent(out IPoolable poolable))
            {
                poolable.OnDespawn();
            }

            pool.Release(item);
        }

        ///  Уничтожает все выключенные объекты пула и его контейнер. Вызывай в OnDestroy владельца. 
        public void Dispose()
        {
            pool.Dispose();

            if (ownsContainer && container != null)
            {
                UnityEngine.Object.Destroy(container.gameObject);
            }
        }

        //=========================================ВНУТРЕННЕЕ=================================================

        private T Create()
        {
            T item = UnityEngine.Object.Instantiate(prefab, container);
            item.gameObject.SetActive(false);

            // Теперь объект умеет вернуть себя в пул через this.ReturnToPool().
            // Добавляется уже после Instantiate, поэтому кэшировать PooledObject в Awake бессмысленно.
            var pooled = item.gameObject.AddComponent<PooledObject>();
            pooled.Bind(() => Release(item));

            return item;
        }

        private void OnGet(T item)
        {
            item.transform.SetPositionAndRotation(nextPosition, nextRotation);
            item.gameObject.SetActive(true);
        }

        private void OnRelease(T item)
        {
            item.gameObject.SetActive(false);
            item.transform.SetParent(container, false); // вернуть в контейнер, если объект успели перевесить
        }

        private void OnDestroyItem(T item)
        {
            if (item) UnityEngine.Object.Destroy(item.gameObject);
        }

        private void Prewarm(int count)
        {
            if (count <= 0) return;

            var items = new List<T>(count);
            for (int i = 0; i < count; i++) items.Add(pool.Get());
            foreach (var item in items) pool.Release(item);
        }
    }
}