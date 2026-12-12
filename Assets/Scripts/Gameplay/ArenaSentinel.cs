using System.Collections.Generic;
using TCT.Core;
using UnityEngine;

namespace TCT.Gameplay
{
    public class ArenaSentinel : MonoBehaviour, IMeleeTarget
    {
        private enum State { Roam, Windup, Recover, Drop, Collected }
        [SerializeField] private ArenaFighter fighter;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private GameObject crest;
        [SerializeField] private GameObject drop;
        [SerializeField] private float minX = -1f, maxX = 7f;
        [SerializeField] private float maxHealth = 120f, damage = 20f;
        [SerializeField, Min(0f)] private float playerStunDuration;
        [SerializeField] private LootTable loot;
        private ComponentPool<SpriteRenderer> pickupPool;
        private readonly List<(SpriteRenderer sprite, ResourceDefinition resource, int amount)> pickups = new();
        private DemoExpedition expedition;
        private Vector3 spawn;
        private State state;
        private VerticalKnockback verticalKnockback;
        private float until, patrolDirection, hitFlashUntil;
        private int strikeDirection;
        private Color baseColor, hitColor;
        float IMeleeTarget.ExecutableHealth => 0f;
        MeleeTargetType IMeleeTarget.TargetType => MeleeTargetType.Sentinel;
        bool IMeleeTarget.IsInVerticalKnockback => verticalKnockback.IsActive;
        bool IMeleeTarget.IsAirborne => verticalKnockback.IsActive || transform.position.y > spawn.y + 0.06f;
        public float Health { get; private set; }
        public Bounds HitBounds => body.bounds;
        public bool IsAlive => Health > 0f;

        private void Awake()
        {
            spawn = transform.position;
            baseColor = body.color;
            expedition = fighter.GetComponent<DemoExpedition>();
            drop.SetActive(false);
            pickupPool = new ComponentPool<SpriteRenderer>(drop.GetComponent<SpriteRenderer>(), transform);
        }

        private void OnDestroy() => pickupPool?.Dispose();

        public void ResetEncounter()
        {
            foreach (var item in pickups) pickupPool.Release(item.sprite);
            pickups.Clear();
            transform.position = spawn;
            verticalKnockback = default;
            Health = maxHealth;
            state = State.Roam;
            patrolDirection = -1f;
            hitFlashUntil = 0f;
            body.enabled = true;
            body.color = baseColor;
            crest.SetActive(true);
            drop.SetActive(false);
        }

        private void Update()
        {
            if (expedition.MenuBlocksGameplay || Time.timeScale <= 0f) return;
            Vector2 delta = fighter.transform.position - transform.position;
            if (state == State.Drop)
            {
                for (int i = pickups.Count - 1; i >= 0; i--)
                {
                    var item = pickups[i];
                    var position = item.sprite.transform.position;
                    position.y = spawn.y - 0.26f + 0.06f * Mathf.Sin(4f * Time.time + i);
                    item.sprite.transform.position = position;
                    if (fighter.Defeated || ((Vector2)(fighter.transform.position-position)).sqrMagnitude > 0.42f) continue;
                    pickups.RemoveAt(i);
                    pickupPool.Release(item.sprite);
                    expedition.Collect(item.resource, item.amount);
                }
                if (pickups.Count == 0) state = State.Collected;
                return;
            }
            if (!IsAlive || fighter.Defeated) return;
            if (verticalKnockback.IsActive)
            {
                Vector3 position = transform.position;
                position.y = verticalKnockback.Advance(position.y, spawn.y, float.PositiveInfinity, Time.deltaTime);
                transform.position = position;
                body.color = Time.time < hitFlashUntil ? hitColor : baseColor;
                return;
            }

            bool sameHeight = Mathf.Abs(delta.y) < 1.05f;
            if (state == State.Windup && Time.time >= until)
            {
                float forward = delta.x * strikeDirection;
                if (sameHeight && forward >= -0.2f && forward <= 1.5f)
                    fighter.ReceiveAttack(damage, transform.position, playerStunDuration);
                state = State.Recover;
                until = Time.time + 0.7f;
            }
            else if (state == State.Recover && Time.time >= until) state = State.Roam;
            else if (state == State.Roam)
            {
                if (sameHeight && Mathf.Abs(delta.x) <= 1.15f)
                {
                    state = State.Windup;
                    strikeDirection = delta.x >= 0f ? 1 : -1;
                    until = Time.time + 0.48f;
                }
                else
                {
                    bool chasing = sameHeight && Mathf.Abs(delta.x) < 5f;
                    if (transform.position.x <= minX) patrolDirection = 1f;
                    if (transform.position.x >= maxX) patrolDirection = -1f;
                    float dir = chasing ? Mathf.Sign(delta.x) : patrolDirection;
                    Move(dir * (chasing ? 2.4f : 1.1f) * Time.deltaTime);
                }
            }
            body.color = Time.time < hitFlashUntil ? hitColor
                : state == State.Windup ? new Color(1f, 0.77f, 0.16f) : baseColor;
        }

        void IMeleeTarget.Hit(MeleeHit hit)
        {
            if (!IsAlive || hit.Damage <= 0f) return;
            Health = Mathf.Max(0f, Health - hit.Damage);
            if (!hit.VerticalKnockback.IsActive) Move(hit.Direction.x * hit.Knockback);
            hitFlashUntil = Time.time + hit.FlashDuration;
            hitColor = Color.Lerp(baseColor, hit.FlashColor, hit.FlashStrength);
            if (hit.FlashDuration > 0f) body.color = hitColor;
            if (IsAlive)
            {
                if (hit.VerticalKnockback.IsActive) verticalKnockback = hit.VerticalKnockback;
                if (state != State.Recover || until < Time.time + 0.14f)
                    until = Time.time + 0.14f;
                state = State.Recover;
                return;
            }
            state = State.Drop;
            body.enabled = false;
            crest.SetActive(false);
            var rewards = loot.Resolve(hit.Loot);
            foreach (var item in rewards.Entries)
            {
                var sprite = pickupPool.Get(transform.position, Quaternion.Euler(0,0,45));
                sprite.color = item.Key.pickupColor;
                pickups.Add((sprite, item.Key, item.Value));
            }
            for (int i = 0; i < pickups.Count; i++)
            {
                var offset = (i - (pickups.Count - 1) * 0.5f) * 0.9f;
                pickups[i].sprite.transform.position = transform.position + Vector3.right * offset;
            }
        }

        private void Move(float step)
        {
            Vector3 p = transform.position;
            p.x = Mathf.Clamp(p.x + step, minX, maxX);
            transform.position = p;
        }
    }
}
