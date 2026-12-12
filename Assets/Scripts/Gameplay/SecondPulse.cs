using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TCT.Gameplay
{
    // One instance owns one cast, including any transferred vessels and terminal heart.
    internal sealed class SecondPulse : MonoBehaviour
    {
        private const float Delay = 0.4f;
        private const float TransferRadius = 3.5f;
        private readonly List<Link> links = new();
        private readonly HashSet<IMeleeTarget> visited = new();
        private readonly List<Vector2> kills = new();
        private readonly List<Collider2D> contacts = new();
        private ContactFilter2D filter;
        private Material material;
        private ArenaFighter fighter;
        private DemoExpedition expedition;
        private PlayerController movement;
        private LineRenderer leftSlit, rightSlit;
        private KillingBlow loot;
        private float damage, crit, critMultiplier, execute;
        private Vector2? heartPosition;
        private bool earnCharge;

        private sealed class Link
        {
            internal IMeleeTarget target;
            internal Collider2D collider;
            internal Vector2? source;
            internal Vector2 end;
            internal LineRenderer vessel;
        }

        internal void Cast(ArenaFighter owner, DemoExpedition game, ContactFilter2D layers,
            bool circle, bool charged, int facing, float power, float criticalChance,
            float multiplier, float executionChance, KillingBlow killingBlow)
        {
            fighter = owner;
            movement = owner.GetComponent<PlayerController>();
            expedition = game;
            filter = layers;
            loot = killingBlow;
            damage = power;
            crit = criticalChance;
            critMultiplier = multiplier;
            execute = executionChance;
            earnCharge = !charged;
            transform.SetParent(owner.transform, false);
            bool wide = game.HasArtery(circle ? "wideCircle" : "wideFan");
            float radius = circle ? (wide ? 4.5f : 3f) * (charged ? 1.65f : 1f) : wide ? 5f : 3.6f;
            Vector2 origin = owner.transform.position;
            Physics2D.OverlapCircle(origin, radius, filter, contacts);
            foreach (var contact in contacts)
            {
                Vector2 delta = contact.ClosestPoint(origin) - origin;
                if (!circle && delta.x * facing < delta.magnitude * (wide ? 0.34f : 0.64f)) continue;
                Attach(contact, null);
            }
            leftSlit = NewSlit();
            rightSlit = NewSlit();
            if (links.Count > 0) StartCoroutine(Chain());
            else StartCoroutine(ReachAndRetract(circle, wide, facing, radius));
        }

        private IEnumerator ReachAndRetract(bool circle, bool wide, int facing, float radius)
        {
            var tips = new LineRenderer[circle ? 8 : 5];
            for (int i = 0; i < tips.Length; i++) tips[i] = NewLine("Свободная артерия", 3, 0.04f);
            float started = Time.time;
            const float duration = 0.22f;
            while (Time.time - started < duration)
            {
                float extension = Mathf.Sin(Mathf.PI * (Time.time - started) / duration);
                Vector2 chest = Chest;
                Vector2 left = PlaceSlit(leftSlit, chest, -1f);
                Vector2 right = PlaceSlit(rightSlit, chest, 1f);
                for (int i = 0; i < tips.Length; i++)
                {
                    float angle = circle ? i * 360f / tips.Length :
                        Mathf.Lerp(-1f, 1f, i / (tips.Length - 1f)) * (wide ? 70f : 50f);
                    angle *= Mathf.Deg2Rad;
                    Vector2 aim = new(facing * Mathf.Cos(angle), Mathf.Sin(angle));
                    Vector2 origin = aim.x < 0f ? left : right;
                    Vector2 end = origin + radius * extension * aim;
                    tips[i].SetPosition(0, origin);
                    tips[i].SetPosition(1, (origin + end) * 0.5f + Vector2.down * (0.18f * extension));
                    tips[i].SetPosition(2, end);
                }
                yield return null;
            }
            Destroy(gameObject);
        }

        private Vector2 Chest => new(fighter.transform.position.x, movement.FeetY + movement.BodyHeight * 0.59f);

        private bool Available(Collider2D contact, out IMeleeTarget target)
        {
            target = contact.GetComponentInParent<IMeleeTarget>();
            return target != null && target.IsAlive && target.TargetType != MeleeTargetType.Dummy &&
                !visited.Contains(target);
        }

        private void Attach(Collider2D contact, Vector2? source)
        {
            if (!Available(contact, out var target)) return;
            visited.Add(target);
            links.Add(new Link { target = target, collider = contact, source = source,
                end = contact.bounds.center, vessel = NewLine("Артерия", 16, 0.052f) });
        }

        private IEnumerator Chain()
        {
            yield return Beat();
            leftSlit.enabled = rightSlit.enabled = false;
            if (expedition.HasArtery("overflow"))
            {
                foreach (Vector2 body in kills)
                {
                    Physics2D.OverlapCircle(body, TransferRadius, filter, contacts);
                    Collider2D nearest = null;
                    float best = float.PositiveInfinity;
                    foreach (var contact in contacts)
                    {
                        if (!Available(contact, out _)) continue;
                        float distance = (contact.ClosestPoint(body) - body).sqrMagnitude;
                        if (distance >= best) continue;
                        nearest = contact;
                        best = distance;
                    }
                    if (nearest) Attach(nearest, body);
                }
                if (links.Count > 0) yield return Beat();
            }
            if (heartPosition.HasValue)
            {
                Vector2 center = heartPosition.Value;
                var heart = NewLine("Временное сердце", 33, 0.13f);
                for (int i = 0; i < heart.positionCount; i++)
                {
                    float t = i * Mathf.PI / 16f;
                    Vector2 point = new(16f * Mathf.Pow(Mathf.Sin(t), 3),
                        13f * Mathf.Cos(t) - 5f * Mathf.Cos(2*t) - 2f * Mathf.Cos(3*t) - Mathf.Cos(4*t));
                    heart.SetPosition(i, center + point * 0.025f);
                }
                yield return new WaitForSeconds(Delay);
                visited.Clear();
                Physics2D.OverlapCircle(center, TransferRadius, filter, contacts);
                foreach (var contact in contacts) Attach(contact, center);
                Draw(true);
                Strike();
                yield return new WaitForSeconds(0.12f);
            }
            Destroy(gameObject);
        }

        private IEnumerator Beat()
        {
            float due = Time.time + Delay;
            while (Time.time < due)
            {
                Draw(false, Mathf.Clamp01((Time.time - due + Delay) / 0.065f));
                yield return null;
            }
            Draw(true);
            Strike();
            if (!heartPosition.HasValue && kills.Count >= 3 && expedition.HasArtery("heart"))
            {
                Vector2 center = Vector2.zero;
                foreach (var position in kills) center += position;
                heartPosition = center / kills.Count;
            }
            yield return new WaitForSeconds(0.09f);
            foreach (var link in links) Destroy(link.vessel.gameObject);
            links.Clear();
        }

        private void Strike()
        {
            kills.Clear();
            foreach (var link in links)
            {
                if (!link.collider || !link.target.IsAlive) continue;
                Vector2 source = link.source ?? (Vector2)fighter.transform.position;
                float power = crit > 0f && Random.value < crit ? damage * critMultiplier : damage;
                if (execute > 0f && link.target.ExecutableHealth > power && Random.value < execute)
                    power = link.target.ExecutableHealth;
                link.target.Hit(new MeleeHit(power, (link.end - source).normalized, loot, 0.14f,
                    0.16f, 1f, new Color(1f, 0.38f, 0.48f), default));
                if (!link.target.IsAlive) kills.Add(link.end);
                if (earnCharge)
                {
                    fighter.GainPulseCharge();
                    earnCharge = false;
                }
            }
        }

        private LineRenderer NewLine(string label, int points, float width)
        {
            if (!material) material = new Material(Shader.Find("Sprites/Default"));
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = material;
            line.sortingOrder = 26;
            line.positionCount = points;
            line.widthMultiplier = width;
            line.startColor = new Color(0.55f, 0.035f, 0.09f);
            line.endColor = new Color(0.9f, 0.12f, 0.21f);
            line.numCapVertices = line.numCornerVertices = 2;
            return line;
        }

        private LineRenderer NewSlit()
        {
            var slit = NewLine("Прорезь под рёбрами", 3, 0.075f);
            slit.startColor = slit.endColor = new Color(0.39f, 0.015f, 0.055f);
            slit.widthCurve = new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.5f, 1f),
                new Keyframe(1f, 0.12f));
            return slit;
        }

        private Vector2 PlaceSlit(LineRenderer slit, Vector2 chest, float side)
        {
            Vector2 mouth = chest + Vector2.right * (side * movement.BodyHeight * 0.105f);
            slit.SetPosition(0, mouth + new Vector2(-side * 0.09f, 0.035f));
            slit.SetPosition(1, mouth);
            slit.SetPosition(2, mouth + new Vector2(side * 0.07f, 0.06f));
            return mouth;
        }

        private void Draw(bool taut, float extension = 1f)
        {
            Vector2 chest = Chest;
            Vector2 left = PlaceSlit(leftSlit, chest, -1f);
            Vector2 right = PlaceSlit(rightSlit, chest, 1f);
            foreach (var link in links)
            {
                if (!link.collider || !link.target.IsAlive)
                {
                    link.vessel.enabled = false;
                    continue;
                }
                Vector2 end = link.end = link.collider.bounds.center;
                Vector2 start = link.source ?? (end.x >= chest.x ? right : left);
                end = Vector2.Lerp(start, end, extension);
                Vector2 fork = Vector2.Lerp(start, end, 0.79f);
                float sag = taut ? 0f : Mathf.Min(0.55f, Vector2.Distance(start, end) * 0.19f);
                var line = link.vessel;
                for (int i = 0; i <= 5; i++)
                {
                    float t = i / 5f;
                    line.SetPosition(i, Vector2.Lerp(start, fork, t) + Vector2.down * (4f * t * (1f-t) * sag));
                }
                Vector2 normal = Vector2.Perpendicular((end - start).normalized) * 0.1f;
                line.SetPosition(6, Vector2.Lerp(fork, end, 0.55f) + normal);
                for (int i = 0; i <= 6; i++)
                {
                    float angle = i * Mathf.PI / 3f;
                    line.SetPosition(7+i, end + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.085f);
                }
                line.SetPosition(14, Vector2.Lerp(fork, end, 0.55f) - normal);
                line.SetPosition(15, fork);
                if (taut)
                {
                    line.widthMultiplier = 0.085f;
                    line.startColor = line.endColor = new Color(1f, 0.32f, 0.42f);
                }
            }
        }

        private void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
