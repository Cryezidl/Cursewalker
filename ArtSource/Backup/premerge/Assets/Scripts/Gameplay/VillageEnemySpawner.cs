using System.Collections.Generic;
using UnityEngine;

namespace TCT.Gameplay
{
    public sealed class VillageEnemySpawner : MonoBehaviour
    {
        private const int MaxAlive = 5;
        private const float SpawnDelay = 0.45f;
        private const float MinSpawnDistance = 8.5f;
        private const float MaxSpawnDistance = 19f;

        [SerializeField] private VillageRoute route;
        [SerializeField] private BloodEnemy humanoid, fox, calyptra;
        [SerializeField] private LayerMask terrain;

        private readonly List<BloodEnemy> spawned = new();
        private readonly BloodEnemy[] rotation = new BloodEnemy[5];
        private ArenaFighter hero;
        private DemoExpedition expedition;
        private int nextSpecies = 5;
        private bool extraFox;
        private float nextSpawn;

        private float VillageStart => route.VillageEntrance + 0.8f;
        private float VillageEnd => route.VillageEnd - 0.8f;

        private void Awake()
        {
            hero = FindFirstObjectByType<ArenaFighter>();
            if (hero) expedition = hero.GetComponent<DemoExpedition>();
        }

        public void ResetSpawns()
        {
            foreach (var enemy in spawned)
            {
                if (!enemy) continue;
                enemy.gameObject.SetActive(false);
                Destroy(enemy.gameObject);
            }
            spawned.Clear();
            nextSpecies = rotation.Length;
            extraFox = false;
            nextSpawn = Time.time + SpawnDelay;
        }

        private void Update()
        {
            if (!hero || !expedition || expedition.MenuBlocksGameplay) return;
            int alive = 0;
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                var enemy = spawned[i];
                if (enemy && enemy.IsAlive) alive++;
                else if (!enemy || !enemy.HasPendingLoot)
                {
                    if (enemy) Destroy(enemy.gameObject);
                    spawned.RemoveAt(i);
                }
            }

            float heroX = hero.transform.position.x;
            if (hero.Defeated || !route.IsVillage(heroX))
            {
                nextSpawn = Time.time + SpawnDelay;
                return;
            }
            if (alive >= MaxAlive || Time.time < nextSpawn) return;

            if (!TryFindSpawn(heroX, out var point))
            {
                nextSpawn = Time.time + SpawnDelay;
                return;
            }

            if (nextSpecies == rotation.Length) ShuffleRotation();
            var prefab = rotation[nextSpecies++];
            if (prefab == calyptra) point.y += 1.65f;
            var enemyInstance = Instantiate(prefab, point, Quaternion.identity, transform);
            enemyInstance.SetVillageBounds(VillageStart, VillageEnd);
            spawned.Add(enemyInstance);
            nextSpawn = Time.time + Random.Range(1.35f, 2.05f);
        }

        private void ShuffleRotation()
        {
            rotation[0] = rotation[1] = humanoid;
            rotation[2] = fox;
            rotation[3] = calyptra;
            rotation[4] = extraFox ? fox : humanoid;
            extraFox = !extraFox;
            for (int i = rotation.Length - 1; i > 0; i--)
            {
                int other = Random.Range(0, i + 1);
                (rotation[i], rotation[other]) = (rotation[other], rotation[i]);
            }
            nextSpecies = 0;
        }

        private bool TryFindSpawn(float heroX, out Vector2 position)
        {
            float leftMin = Mathf.Max(VillageStart, heroX - MaxSpawnDistance);
            float leftMax = Mathf.Min(VillageEnd, heroX - MinSpawnDistance);
            float rightMin = heroX + MinSpawnDistance;
            float rightMax = Mathf.Min(VillageEnd, heroX + MaxSpawnDistance);
            float leftSize = Mathf.Max(0f, leftMax - leftMin);
            float rightSize = Mathf.Max(0f, rightMax - rightMin);

            for (int attempt = 0; attempt < 12 && leftSize + rightSize > 0f; attempt++)
            {
                float offset = Random.Range(0f, leftSize + rightSize);
                float x = offset < leftSize ? leftMin + offset : rightMin + offset - leftSize;
                var floor = Physics2D.Raycast(new Vector2(x, 6f), Vector2.down, 10f, terrain);
                if (!floor || floor.normal.y < 0.8f ||
                    Physics2D.OverlapBox(floor.point + Vector2.up * 0.65f, new Vector2(1.35f, 1.1f), 0f, terrain))
                    continue;

                bool occupied = spawned.Exists(enemy => enemy && enemy.IsAlive && Mathf.Abs(enemy.transform.position.x - x) < 2.1f);
                if (occupied) continue;
                position = floor.point + Vector2.up * 0.02f;
                return true;
            }

            position = default;
            return false;
        }
    }
}
