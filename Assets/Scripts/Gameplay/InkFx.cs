using System.Collections.Generic;
using UnityEngine;

namespace TCT.Gameplay
{
    /// <summary>
    /// Brush-ink hit effects: a directional splash, flying drops that leave stains on the road,
    /// plus the rising ink column / embers used when the hero comes back at the campfire.
    /// One instance lives in the scene; the static calls are no-ops without it.
    /// </summary>
    public sealed class InkFx : MonoBehaviour
    {
        [SerializeField] private Sprite[] splashes;
        [SerializeField] private Sprite[] drops;
        [SerializeField] private Sprite stain, column, ember, glow;
        [SerializeField] private Material material;
        [SerializeField] private Sprite dangerRing, dangerWash;
        [SerializeField] private float groundY = 0.5f;
        [SerializeField] private int maxStains = 40;

        internal static readonly Color Blood = new(0.3f, 0.03f, 0.06f);
        internal static readonly Color Ink = new(0.09f, 0.065f, 0.08f);
        private static readonly Color Dust = new(0.3f, 0.25f, 0.27f);
        private static readonly Color EmberColor = new(1f, 0.52f, 0.2f);

        private static InkFx instance;

        private sealed class Particle
        {
            public SpriteRenderer sr;
            public Vector2 velocity;
            public float born, life, gravity, spin, scaleFrom, scaleTo, popTime, fadeFrom, rise;
            public Color color;
            public bool stains, flicker;
            public Vector2 stretch;
        }

        private readonly List<Particle> live = new();
        private readonly Stack<SpriteRenderer> pool = new();
        private readonly Queue<Particle> stains = new();

        private void Awake() => instance = this;
        private void OnDestroy() { if (instance == this) instance = null; }

        // ------------------------------------------------------------------ hooks

        internal static Sprite DangerRingSprite => instance ? instance.dangerRing : null;
        internal static Sprite DangerWashSprite => instance ? instance.dangerWash : null;
        internal static Material SpriteMaterial => instance ? instance.material : null;
        internal static Sprite StainSprite => instance ? instance.stain : null;
        internal static Sprite ColumnSprite => instance ? instance.column : null;
        internal static Sprite GlowSprite => instance ? instance.glow : null;

        internal static void EnemyHit(Vector2 position, Vector2 direction, bool kill)
        {
            if (!instance) return;
            instance.Splash(position, direction, kill ? 1.5f : 0.95f, Blood, kill ? 16 : 8);
            Sfx.Play(kill ? "Kill" : "HitFlesh", position);
            if (kill) instance.KillShake();
        }

        internal static void DummyHit(Vector2 position, Vector2 direction)
        {
            if (!instance) return;
            instance.Splash(position, direction, 0.6f, Dust, 4, false);
            Sfx.Play("HitWood", position);
        }

        internal static void HeroHurt(Vector2 position, Vector2 direction, bool defeated)
        {
            if (!instance) return;
            instance.Splash(position, direction, defeated ? 1.8f : 0.75f, Ink, defeated ? 22 : 6);
            Sfx.Play("HeroHurt", position, defeated ? 1f : 0.8f, defeated ? 0.8f : 1f);
            instance.hurtFlash = defeated ? 1f : 0.75f;
        }

        // ------------------------------------------------------------------ screen feedback

        [SerializeField] private Texture2D vignette;
        private float hurtFlash, heartbeat;
        private ArenaFighter hero;
        private CombatCameraShake shake;

        private void KillShake()
        {
            if (!shake) shake = FindFirstObjectByType<CombatCameraShake>();
            if (shake) shake.Shake(0.11f, 0.2f, 24f);
        }

        private void OnGUI()
        {
            if (!vignette || Event.current.type != EventType.Repaint) return;
            if (!hero) hero = FindFirstObjectByType<ArenaFighter>();
            float low = 0f;
            if (hero && !hero.Defeated && hero.MaxHealth > 0f)
            {
                float hp = hero.Health / hero.MaxHealth;
                if (hp < 0.35f)
                {
                    heartbeat += Time.deltaTime * Mathf.Lerp(1.9f, 1.1f, hp / 0.35f);
                    float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(heartbeat * Mathf.PI * 2f)), 6f);
                    low = (0.35f + 0.4f * beat) * (0.45f + 0.55f * (1f - hp / 0.35f));
                }
            }
            hurtFlash = Mathf.MoveTowards(hurtFlash, 0f, Time.unscaledDeltaTime * 2.2f);
            float a = Mathf.Clamp01(Mathf.Max(hurtFlash * 0.8f, low));
            if (a <= 0.01f) return;
            var previous = GUI.color;
            GUI.depth = 10;
            GUI.color = new Color(0.42f, 0.03f, 0.06f, a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vignette, ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }

        internal static void Respawn(Vector2 heroFeet, Vector2 fire)
        {
            if (!instance) return;
            instance.Column(heroFeet);
            instance.Embers(fire, 26);
            instance.Glow(fire, 3.2f, 1.4f);
        }

        // ------------------------------------------------------------------ effects

        private void Splash(Vector2 at, Vector2 dir, float size, Color color, int dropCount, bool stainsOnLand = true)
        {
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
            dir.Normalize();
            if (splashes != null && splashes.Length > 0)
            {
                var p = Spawn(splashes[Random.Range(0, splashes.Length)], at, color, 6);
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + Random.Range(-25f, 25f);
                p.sr.transform.rotation = Quaternion.Euler(0, 0, angle);
                p.life = 0.5f;
                p.scaleFrom = 0.3f * size;
                p.scaleTo = 0.62f * size;
                p.popTime = 0.07f;
                p.fadeFrom = 0.35f;
            }
            if (drops == null || drops.Length == 0) return;
            for (int i = 0; i < dropCount; i++)
            {
                var p = Spawn(drops[Random.Range(0, drops.Length)], at, color, 6);
                p.velocity = dir * Random.Range(1.5f, 5.5f) * size + new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(0.8f, 3.6f));
                p.gravity = 13f;
                p.life = Random.Range(0.7f, 1.2f);
                p.scaleFrom = p.scaleTo = Random.Range(0.07f, 0.17f) * Mathf.Sqrt(size);
                p.fadeFrom = 0.75f;
                p.stains = stainsOnLand;
            }
        }

        private void Column(Vector2 feet)
        {
            if (!column) return;
            var p = Spawn(column, feet, Ink, 7);
            p.life = 1.15f;
            p.scaleFrom = 0.62f;
            p.scaleTo = 0.7f;
            p.stretch = new Vector2(1f, 1.15f);
            p.fadeFrom = 0.15f;
            p.rise = 0.9f;
        }

        private void Embers(Vector2 at, int count)
        {
            if (!ember) return;
            for (int i = 0; i < count; i++)
            {
                var p = Spawn(ember, at + new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0f, 0.3f)), EmberColor, 8);
                p.velocity = new Vector2(Random.Range(-0.9f, 0.9f), Random.Range(1.2f, 3.4f));
                p.gravity = -0.6f;
                p.life = Random.Range(0.9f, 1.8f);
                p.scaleFrom = Random.Range(0.06f, 0.13f);
                p.scaleTo = 0.02f;
                p.fadeFrom = 0.4f;
                p.flicker = true;
            }
        }

        private void Glow(Vector2 at, float size, float life)
        {
            if (!glow) return;
            var p = Spawn(glow, at + Vector2.up * 0.3f, new Color(1f, 0.45f, 0.18f, 0.75f), 1);
            p.life = life;
            p.scaleFrom = size * 0.6f;
            p.scaleTo = size;
            p.popTime = 0.15f;
            p.fadeFrom = 0.2f;
        }

        private void Stain(Vector2 at, Color color)
        {
            if (!stain) return;
            while (stains.Count >= maxStains)
            {
                var old = stains.Dequeue();
                old.life = Mathf.Min(old.life, Time.time - old.born + 0.3f);
            }
            var p = Spawn(stain, new Vector2(at.x, groundY - 0.07f), color * new Color(1f, 1f, 1f, 0.85f), -5);
            p.life = 7f;
            p.scaleFrom = p.scaleTo = Random.Range(0.22f, 0.42f);
            p.stretch = new Vector2(1f, Random.Range(0.55f, 0.85f));
            p.fadeFrom = 0.7f;
            stains.Enqueue(p);
        }

        // ------------------------------------------------------------------ pool

        private Particle Spawn(Sprite sprite, Vector2 at, Color color, int order)
        {
            SpriteRenderer sr;
            if (pool.Count > 0) sr = pool.Pop();
            else
            {
                sr = new GameObject("ink fx").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(transform, false);
                if (material) sr.sharedMaterial = material;
            }
            sr.gameObject.SetActive(true);
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.color = color;
            sr.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 0, Random.Range(0f, 360f) * (order == 6 ? 1f : 0f)));
            var p = new Particle { sr = sr, born = Time.time, life = 1f, color = color, stretch = Vector2.one, scaleFrom = 1f, scaleTo = 1f };
            live.Add(p);
            return p;
        }

        private void Update()
        {
            float now = Time.time, dt = Time.deltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                float t = (now - p.born) / p.life;
                if (t >= 1f || !p.sr)
                {
                    if (p.sr)
                    {
                        p.sr.gameObject.SetActive(false);
                        pool.Push(p.sr);
                    }
                    live.RemoveAt(i);
                    continue;
                }
                var tr = p.sr.transform;
                if (p.velocity != Vector2.zero || p.gravity != 0f)
                {
                    p.velocity.y -= p.gravity * dt;
                    var pos = (Vector2)tr.position + p.velocity * dt;
                    if (p.stains && pos.y <= groundY && p.velocity.y < 0f)
                    {
                        Stain(pos, p.color);
                        p.life = 0f;
                    }
                    tr.position = pos;
                }
                if (p.rise > 0f) tr.position += Vector3.up * (p.rise * dt);
                float grow = p.popTime > 0f ? Mathf.Clamp01((now - p.born) / p.popTime) : t;
                float s = Mathf.Lerp(p.scaleFrom, p.scaleTo, 1f - (1f - grow) * (1f - grow));
                tr.localScale = new Vector3(s * p.stretch.x, s * p.stretch.y, 1f);
                float alpha = t < p.fadeFrom ? 1f : 1f - (t - p.fadeFrom) / (1f - p.fadeFrom);
                if (p.flicker) alpha *= 0.6f + 0.4f * Mathf.PerlinNoise(p.born * 13f, now * 9f);
                var c = p.color;
                c.a *= alpha;
                p.sr.color = c;
            }
        }
    }
}
