using UnityEngine;

namespace TCT.Gameplay
{
    // Paints a LineRenderer warning circle as an ink brush ring over a mottled wash.
    // The LineRenderer stays the source of truth (enabled / colour alpha / width set by gameplay);
    // it just stops drawing itself. Width > 0.1 is read as the detonation flash.
    [DefaultExecutionOrder(600)]
    public sealed class InkDangerRing : MonoBehaviour
    {
        private static readonly Color Ink = new(0.16f, 0.02f, 0.04f);
        private static readonly Color Ember = new(1f, 0.42f, 0.14f);

        private LineRenderer source;
        private SpriteRenderer ring, wash, flare;
        private float radius, shownSince, spin;
        private bool wasOn, wasBlast;

        internal static void Attach(LineRenderer line, float radius)
        {
            var sRing = InkFx.DangerRingSprite;
            var sWash = InkFx.DangerWashSprite;
            if (!line || !sRing || !sWash) return;
            var d = line.gameObject.AddComponent<InkDangerRing>();
            d.source = line;
            d.radius = radius;
            d.wash = d.Make("Ink wash", sWash, line.sortingOrder - 2);
            d.ring = d.Make("Ink ring", sRing, line.sortingOrder);
            d.flare = d.Make("Ember ring", sRing, line.sortingOrder + 1);
            line.forceRenderingOff = true;
        }

        private SpriteRenderer Make(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            var mat = InkFx.SpriteMaterial;
            if (mat) sr.sharedMaterial = mat;
            sr.sortingLayerID = source.sortingLayerID;
            sr.sortingOrder = order;
            sr.enabled = false;
            // sprite art spans 0.88..0.9 of its half-size -> fit to the gameplay radius
            float size = sprite.bounds.size.x * 0.5f * 0.89f;
            go.transform.localScale = Vector3.one * (radius / Mathf.Max(0.01f, size));
            go.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            return sr;
        }

        private void LateUpdate()
        {
            bool on = source && source.enabled;
            if (on && !wasOn)
            {
                shownSince = Time.time;
                if (source.startWidth <= 0.1f) Sfx.Play("BlastFuse", transform.position, 0.8f);
            }
            wasOn = on;
            bool blastNow = on && source.startWidth > 0.1f;
            if (blastNow && !wasBlast) Sfx.Play("Blast", transform.position);
            wasBlast = blastNow;
            ring.enabled = wash.enabled = flare.enabled = on;
            if (!on) return;

            float a = source.startColor.a;
            bool blast = source.startWidth > 0.1f;
            float age = Time.time - shownSince;
            spin += Time.deltaTime * (blast ? 0f : 25f + a * 60f);

            float baseScale = radius / Mathf.Max(0.01f, ring.sprite.bounds.size.x * 0.5f * 0.89f);
            if (blast)
            {
                // the ring is flung outward and dries up; the wash flashes dark then fades
                float k = 1f - a; // 0 -> 1 over the flash
                ring.transform.localScale = Vector3.one * baseScale * (1f + 0.12f * Mathf.Sqrt(k));
                flare.transform.localScale = Vector3.one * baseScale * (1f + 0.22f * Mathf.Sqrt(k));
                wash.transform.localScale = Vector3.one * baseScale * (1f + 0.06f * k);
                ring.color = new Color(Ink.r, Ink.g, Ink.b, a);
                flare.color = new Color(Ember.r, Ember.g, Ember.b, a * 0.9f);
                wash.color = new Color(Ink.r, Ink.g, Ink.b, a * 0.75f);
            }
            else
            {
                // fuse: brush ring "draws in" quickly, pulses with the heat, embers lick the inside
                float drawIn = Mathf.Clamp01(age / 0.18f);
                float heat = Mathf.InverseLerp(0.28f, 0.73f, a);
                float pulse = 1f + Mathf.Sin(Time.time * (6f + heat * 14f)) * 0.025f * (0.4f + heat);
                ring.transform.localScale = Vector3.one * baseScale * Mathf.Lerp(1.25f, 1f, drawIn) * pulse;
                flare.transform.localScale = Vector3.one * baseScale * 0.94f * pulse;
                wash.transform.localScale = Vector3.one * baseScale * Mathf.Lerp(0.6f, 1f, drawIn);
                ring.transform.localRotation = Quaternion.Euler(0, 0, spin);
                flare.transform.localRotation = Quaternion.Euler(0, 0, -spin * 1.3f + 40f);
                ring.color = new Color(Ink.r, Ink.g, Ink.b, drawIn * (0.75f + 0.25f * heat));
                flare.color = new Color(Ember.r, Ember.g, Ember.b, drawIn * heat * (0.35f + 0.25f * Mathf.Sin(Time.time * 21f)));
                wash.color = new Color(Ink.r, Ink.g, Ink.b, drawIn * (0.18f + 0.3f * heat));
            }
        }
    }
}
