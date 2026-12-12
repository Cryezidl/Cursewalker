using UnityEngine;

namespace TCT.Gameplay
{
    /// What the wanderer dropped on dying: an ink pool with a pale wisp rising from it.
    /// Walk into it to take the loot back before it dries up.
    public sealed class DeathTrace : MonoBehaviour
    {
        private const float FadeTime = 40f;
        private static readonly Color Wisp = new(0.93f, 0.88f, 0.84f);
        private static readonly Color Pool = new(0.18f, 0.03f, 0.06f);

        internal ResourceWallet Loot { get; private set; }
        internal float ExpiresAt { get; private set; }
        internal float Remaining => Mathf.Max(0f, ExpiresAt - Time.time);
        private SpriteRenderer pool, column, glow, core;
        private float born, seed;

        internal static DeathTrace Create(Vector2 feet, ResourceWallet loot, float lifetime)
        {
            var go = new GameObject("След смерти");
            go.transform.position = feet;
            var t = go.AddComponent<DeathTrace>();
            t.Loot = loot;
            t.ExpiresAt = Time.time + lifetime;
            t.born = Time.time;
            t.seed = Random.value * 10f;
            t.pool = t.Part("Pool", InkFx.StainSprite, new Vector3(0f, -0.04f, 0f), new Vector3(0.9f, 0.5f, 1f), -1);
            t.column = t.Part("Wisp", InkFx.ColumnSprite, Vector3.zero, new Vector3(0.6f, 1.25f, 1f), 2);
            t.glow = t.Part("Glow", InkFx.GlowSprite, new Vector3(0f, 0.7f, 0f), Vector3.one * 1.6f, 1);
            t.core = t.Part("Core", InkFx.GlowSprite, new Vector3(0f, 0.75f, 0f), Vector3.one * 0.6f, 3);
            return t;
        }

        private SpriteRenderer Part(string name, Sprite sprite, Vector3 pos, Vector3 scale, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (InkFx.SpriteMaterial) sr.sharedMaterial = InkFx.SpriteMaterial;
            sr.sortingOrder = 3 + order;
            return sr;
        }

        private void Update()
        {
            float life = Mathf.Clamp01(Remaining / FadeTime);
            float appear = Mathf.Clamp01((Time.time - born) / 0.8f);
            float a = life * appear;
            float t = Time.time + seed;
            float breath = 0.5f + 0.5f * Mathf.Sin(t * 2.2f);
            if (pool) pool.color = new Color(Pool.r, Pool.g, Pool.b, 0.85f * a);
            if (column)
            {
                column.color = new Color(Wisp.r, Wisp.g, Wisp.b, (0.4f + 0.15f * breath) * a);
                column.transform.localScale = new Vector3(0.6f + 0.06f * Mathf.Sin(t * 3.1f), 1.25f + 0.15f * breath, 1f);
            }
            float bob = 0.08f * Mathf.Sin(t * 1.7f);
            if (glow)
            {
                glow.color = new Color(0.75f, 0.12f, 0.16f, (0.4f + 0.2f * breath) * a);
                glow.transform.localPosition = new Vector3(0f, 0.7f + bob, 0f);
            }
            if (core)
            {
                core.color = new Color(Wisp.r, Wisp.g, Wisp.b, (0.7f + 0.3f * breath) * a);
                core.transform.localPosition = new Vector3(0f, 0.75f + bob, 0f);
            }
        }

        internal bool Touches(Vector2 heroFeet) =>
            Mathf.Abs(heroFeet.x - transform.position.x) < 0.8f && Mathf.Abs(heroFeet.y - transform.position.y) < 1.6f;
    }
}
