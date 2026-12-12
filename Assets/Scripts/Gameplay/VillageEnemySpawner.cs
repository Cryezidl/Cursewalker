using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace TCT.Gameplay
{
    // Use the final gameplay camera pose after Cinemachine has followed the hero.
    [DefaultExecutionOrder(10000)]
    public sealed class VillageEnemySpawner : MonoBehaviour
    {
        [Serializable]
        private sealed class Approach
        {
            public Transform marker;
            public BloodEnemy[] largeEnemies = Array.Empty<BloodEnemy>();
            [Min(0)] public int startingRats = 5;
            [Min(0)] public int peakRats = 9;
            [Min(1f)] public float ratRefillMultiplier = 1f;

            [NonSerialized] public int RatsAlive;
            [NonSerialized] public int LargeAlive;
            [NonSerialized] public float TimeUntilRatRefill;
        }

        private const int MaxAttackingLargeEnemies = 2;
        private const int SpawnSlots = 17;
        private const float PackSpacing = 0.78f;
        private const float EntryPreparationDistance = 11f;

        [SerializeField] private VillageRoute route;
        [SerializeField] private BloodEnemy rat;
        [SerializeField] private BloodEnemy[] belfrySummons = Array.Empty<BloodEnemy>();
        [SerializeField] private Approach[] approaches = Array.Empty<Approach>();
        [SerializeField] private LayerMask terrain;
        [SerializeField, Min(1)] private int maxAlive = 88;
        [SerializeField, Min(1f)] private float combatTimeToPeak = 60f;
        [SerializeField, Min(0.1f)] private float ratRefillInterval = 2.8f;
        [SerializeField, Min(0.1f)] private float peakRatRefillInterval = 1.65f;
        [SerializeField, Min(0.1f)] private float largeRefillInterval = 4.5f;
        [SerializeField, Min(0.1f)] private float peakLargeRefillInterval = 1.6f;
        [SerializeField, Min(0f)] private float offscreenMargin = 1.5f;

        private readonly List<(BloodEnemy Enemy, Approach Origin)> spawned = new();
        private ArenaFighter hero;
        private Rigidbody2D heroBody;
        private DemoExpedition expedition;
        private Camera gameplayCamera;
        private bool staged;
        private float timeUntilLargeRefill;
        private float heroX;

        internal float CombatTime { get; private set; }
        internal float CombatPressure => Mathf.Clamp01(CombatTime / combatTimeToPeak);
        internal int AliveCount { get; private set; }
        internal int NearbyCount { get; private set; }

        private float VillageStart => route.VillageEntrance + 0.7f;
        private float VillageEnd => route.VillageEnd - 0.8f;

        private void Awake()
        {
            hero = FindFirstObjectByType<ArenaFighter>();
            if (!hero) return;
            heroBody = hero.GetComponent<Rigidbody2D>();
            expedition = hero.GetComponent<DemoExpedition>();
        }

        public void ResetSpawns()
        {
            foreach (var (enemy, _) in spawned)
            {
                if (!enemy) continue;
                enemy.gameObject.SetActive(false);
                Destroy(enemy.gameObject);
            }
            ForgetSpawns();
        }

        internal void ForgetSpawns()
        {
            spawned.Clear();
            NearbyCount = AliveCount = 0;
            staged = false;
            CombatTime = timeUntilLargeRefill = 0f;
            foreach (var approach in approaches) approach.TimeUntilRatRefill = 0f;
        }

        internal bool CanPursueAt(float x) => route.IsVillage(x);

        internal int BelfrySummonCount => 2 + belfrySummons.Length;

        internal BloodEnemy SpawnBelfryEnemy(int index, BelfryBoss boss, Vector2 position, float start, float end, float attackDelay)
        {
            BloodEnemy prefab = index < 2 ? rat : belfrySummons[index - 2];
            if (!prefab) return null;
            if (prefab.IsFlying) position.y += 1.65f;
            var summoned = Instantiate(prefab, position, Quaternion.identity);
            summoned.JoinBelfry(boss, start, end, attackDelay);
            return summoned;
        }

        internal bool HasLargeAttackSlot()
        {
            int attacking = 0;
            foreach (var (enemy, _) in spawned)
                if (enemy && enemy.IsAlive && !enemy.IsRat && enemy.IsAttacking &&
                    ++attacking == MaxAttackingLargeEnemies)
                    return false;
            return true;
        }

        private void LateUpdate()
        {
            if (!hero || !heroBody || !expedition || hero.Defeated || expedition.InHub ||
                expedition.BelfryBlocksVillageSpawns || expedition.MenuBlocksGameplay || Time.deltaTime <= 0f)
                return;
            if (!gameplayCamera) gameplayCamera = Camera.main;
            if (!gameplayCamera) return;

            heroX = heroBody.position.x;
            CountLivingEnemies(out bool engaged);
            bool inVillage = route.IsVillage(heroX);
            bool approachingGate = route.IsRoad(heroX) && heroX >= route.VillageEntrance - EntryPreparationDistance;
            if (!inVillage && (staged || !approachingGate)) return;
            if (inVillage && engaged) CombatTime += Time.deltaTime;

            timeUntilLargeRefill -= Time.deltaTime;
            bool refillLarge = timeUntilLargeRefill <= 0f;
            float pressure = CombatPressure;
            float ratInterval = Mathf.Lerp(ratRefillInterval, peakRatRefillInterval, pressure);
            int largeTarget = refillLarge ? (pressure >= 0.5f ? 2 : 1) : 0;

            foreach (var approach in approaches)
            {
                if (!approach.marker) continue;
                approach.TimeUntilRatRefill -= Time.deltaTime;
                bool refillRats = approach.TimeUntilRatRefill <= 0f;
                if ((!refillRats && !refillLarge) || AliveCount >= maxAlive) continue;

                int ratTarget = refillRats ? Mathf.FloorToInt(Mathf.Lerp(approach.startingRats, approach.peakRats, pressure)) : 0;
                Refill(approach, ratTarget, largeTarget);
                if (refillRats) approach.TimeUntilRatRefill = ratInterval * approach.ratRefillMultiplier;
            }

            staged = true;
            if (refillLarge) timeUntilLargeRefill = Mathf.Lerp(largeRefillInterval, peakLargeRefillInterval, pressure);
        }

        private void CountLivingEnemies(out bool engaged)
        {
            AliveCount = NearbyCount = 0;
            engaged = false;
            foreach (var approach in approaches)
                approach.RatsAlive = approach.LargeAlive = 0;

            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                var (enemy, origin) = spawned[i];
                if (enemy && enemy.IsAlive)
                {
                    AliveCount++;
                    if (Mathf.Abs(enemy.transform.position.x - heroX) <= BloodEnemy.VillageRatAcquireRange)
                        NearbyCount++;
                    if (enemy.IsRat) origin.RatsAlive++;
                    else origin.LargeAlive++;
                    engaged |= enemy.IsEngaged;
                }
                else if (!enemy || !enemy.HasPendingDeathEffects)
                {
                    if (enemy) Destroy(enemy.gameObject);
                    spawned.RemoveAt(i);
                }
            }
        }

        private void Refill(Approach approach, int ratTarget, int largeTarget)
        {
            int ratsNeeded = ratTarget - approach.RatsAlive;
            int largeNeeded = approach.largeEnemies.Length > 0 ? largeTarget - approach.LargeAlive : 0;
            for (int slot = 0; slot < SpawnSlots && AliveCount < maxAlive; slot++)
            {
                // Reserve hidden slots for large enemies even if this approach has lost its rats.
                bool spawnLarge = largeNeeded > 0;
                if (!spawnLarge && ratsNeeded <= 0) break;

                int direction = slot % 2 == 0 ? -1 : 1;
                Vector2 marker = approach.marker.position;
                marker.x += (slot + 1) / 2 * direction * PackSpacing;
                BloodEnemy prefab = spawnLarge ? approach.largeEnemies[Random.Range(0, approach.largeEnemies.Length)] : rat;
                if (!TrySpawnPosition(marker, prefab, out var position)) continue;

                Spawn(prefab, position, approach, 0.12f + approach.RatsAlive * 0.1f);
                if (spawnLarge) largeNeeded--;
                else ratsNeeded--;
            }
        }

        private bool TrySpawnPosition(Vector2 marker, BloodEnemy prefab, out Vector2 position)
        {
            position = default;
            if (marker.x < VillageStart || marker.x > VillageEnd) return false;

            // Leave room for the sprite and for camera movement in the next frame.
            float halfWidth = gameplayCamera.orthographicSize * gameplayCamera.aspect;
            float viewportMargin = offscreenMargin / (2f * halfWidth);
            float screenX = gameplayCamera.WorldToViewportPoint(marker).x;
            if (screenX >= -viewportMargin && screenX <= 1f + viewportMargin ||
                Mathf.Abs(marker.x - heroX) <= halfWidth + offscreenMargin)
                return false;

            var ground = Physics2D.Raycast(marker + Vector2.up * 1.5f, Vector2.down, 3f, terrain);
            float clearance = prefab.IsRat ? 0.55f : 0.83f;
            if (!ground || ground.normal.y < 0.8f || Mathf.Abs(ground.point.y - marker.y) > 0.3f ||
                Physics2D.OverlapBox(ground.point + Vector2.up * 0.52f, new Vector2(clearance, 0.9f), 0f, terrain))
                return false;

            foreach (var (enemy, _) in spawned)
                if (enemy && enemy.IsAlive && Mathf.Abs(enemy.transform.position.x - marker.x) < PackSpacing * 0.85f)
                    return false;

            position = ground.point + Vector2.up * (prefab.IsFlying ? 1.67f : 0.02f);
            return true;
        }

        private void Spawn(BloodEnemy prefab, Vector2 position, Approach approach, float attackDelay)
        {
            var enemy = Instantiate(prefab, position, Quaternion.identity, transform);
            enemy.JoinVillage(this, VillageStart, VillageEnd, attackDelay);
            spawned.Add((enemy, approach));
            AliveCount++;
            if (prefab.IsRat) approach.RatsAlive++;
            else approach.LargeAlive++;
            if (Mathf.Abs(position.x - heroX) <= BloodEnemy.VillageRatAcquireRange) NearbyCount++;
        }
    }
}
