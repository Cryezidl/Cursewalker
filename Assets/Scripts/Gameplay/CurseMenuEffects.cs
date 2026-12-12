using System.Collections.Generic;
using UnityEngine;

namespace TCT.Gameplay
{
    internal sealed class CurseMenuEffects
    {
        private const int EffectSize = 128;
        private static readonly Color UnlockedOutline = new(0.69f, 0.18f, 0.21f);
        private static readonly int UnscaledTime = Shader.PropertyToID("_UnscaledTime");

        private readonly Dictionary<DemonDefinition.Upgrade, float> hoverStrength = new();

        private Material material;
        private RenderTexture sparks;
        private int renderedFrame = -1;

        public void DrawHover(DemonDefinition.Upgrade node, Rect bounds, Rect target)
        {
            if (Event.current.type != EventType.Repaint) return;
            bool hovered = Application.isFocused && target.Contains(Event.current.mousePosition);
            hoverStrength.TryGetValue(node, out float strength);
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            strength = Mathf.MoveTowards(strength, hovered ? 1f : 0f, dt * (hovered ? 9f : 3.5f));
            if (strength <= 0f)
            {
                hoverStrength.Remove(node);
                return;
            }

            hoverStrength[node] = strength;
            if (!EnsureMaterial()) return;
            if (!sparks)
            {
                sparks = new RenderTexture(EffectSize, EffectSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = "Curse node hover",
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }

            if (renderedFrame != Time.frameCount || !sparks.IsCreated())
            {
                material.SetFloat(UnscaledTime, Time.unscaledTime);
                BlitSparks();
                renderedFrame = Time.frameCount;
            }

            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, previous.a * strength);
            GUI.DrawTexture(bounds, sparks, ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }

        public static void DrawUnlockedOutline(Rect rect)
        {
            if (Event.current.type != EventType.Repaint) return;

            const float width = 2.2f;
            Color previous = GUI.color;
            var color = UnlockedOutline;
            color.a = previous.a;
            GUI.color = color;
            var pixel = Texture2D.whiteTexture;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, width), pixel);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - width, rect.width, width), pixel);
            GUI.DrawTexture(new Rect(rect.x, rect.y + width, width, rect.height - 2f * width), pixel);
            GUI.DrawTexture(new Rect(rect.xMax - width, rect.y + width, width, rect.height - 2f * width), pixel);
            GUI.color = previous;
        }

        private bool EnsureMaterial()
        {
            if (material) return true;
            var shader = Resources.Load<Shader>("CurseNodeHover");
            if (!shader || !shader.isSupported) return false;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        private void BlitSparks()
        {
            RenderTexture previous = RenderTexture.active;
            try
            {
                Graphics.Blit(Texture2D.whiteTexture, sparks, material, 0);
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        public void ResetHover() => hoverStrength.Clear();

        public void Release()
        {
            ResetHover();

            if (sparks)
            {
                sparks.Release();
                Object.Destroy(sparks);
                sparks = null;
            }
            if (material)
            {
                Object.Destroy(material);
                material = null;
            }
            renderedFrame = -1;
        }
    }
}
