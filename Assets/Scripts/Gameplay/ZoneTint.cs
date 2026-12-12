using System;
using UnityEngine;

namespace TCT.Gameplay
{
    /// <summary>
    /// Recolours a camera-filling sprite by the camera's X so each part of the route gets its own
    /// mood (fire glow over the village, darkness at the belfry). Zones blend over <see cref="blend"/>.
    /// </summary>
    [DefaultExecutionOrder(1001)]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ZoneTint : MonoBehaviour
    {
        [Serializable]
        public struct Zone
        {
            public float fromX, toX;
            public Color color;
        }

        [SerializeField] private Camera view;
        [SerializeField] private Zone[] zones = Array.Empty<Zone>();
        [SerializeField] private float blend = 6f;
        [SerializeField] private float smoothing = 1.5f;
        [Tooltip("Slow breathing of the alpha, 0 = steady.")]
        [SerializeField] private float flicker = 0.12f;

        private SpriteRenderer sprite;
        private Color current;

        private void Awake()
        {
            sprite = GetComponent<SpriteRenderer>();
            if (!view) view = Camera.main;
            current = Target(view ? view.transform.position.x : 0f);
        }

        private Color Target(float x)
        {
            var sum = Color.clear;
            float weight = 0f;
            foreach (var z in zones)
            {
                // 1 inside the zone, fading to 0 over `blend` units outside it
                float outside = Mathf.Max(z.fromX - x, x - z.toX, 0f);
                float w = 1f - Mathf.Clamp01(outside / Mathf.Max(0.01f, blend));
                if (w <= 0f) continue;
                sum += z.color * w;
                weight += w;
            }
            if (weight <= 0f) return new Color(0f, 0f, 0f, 0f);
            var c = sum / Mathf.Max(1f, weight);
            if (weight < 1f) c = sum;  // fading out at the edge of the last zone
            return c;
        }

        private void LateUpdate()
        {
            if (!view) return;
            var target = Target(view.transform.position.x);
            current = Color.Lerp(current, target, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
            var c = current;
            c.a *= 1f - flicker * (0.5f + 0.5f * Mathf.Sin(Time.time * 0.7f) * Mathf.Sin(Time.time * 1.9f + 1f));
            sprite.color = c;
        }
    }
}
