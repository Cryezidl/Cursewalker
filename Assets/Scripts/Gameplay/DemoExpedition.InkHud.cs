using System;
using System.Collections.Generic;
using UnityEngine;

namespace TCT.Gameplay
{
    // Brush-ink skin for the expedition HUD and the zone title card.
    public sealed partial class DemoExpedition
    {
        [Serializable]
        internal sealed class InkHudLook
        {
            public Font serif, serifBold, serifItalic;
            public Texture2D panel, strip, bar, swash, rule, arrow;
        }

        [SerializeField] private InkHudLook inkHud = new();

        private static readonly Color HudInk = new(0.11f, 0.085f, 0.095f);
        private static readonly Color HudBlood = new(0.47f, 0.07f, 0.1f);
        private static readonly Color HudPaper = new(0.88f, 0.83f, 0.79f);

        private const float ZoneSettle = 0.35f, ZoneDuration = 2.4f;
        private string zoneShown, zonePending, zoneTitle;
        private float zonePendingSince, zoneStartedAt = -100f;
        private readonly HashSet<string> zonesSeen = new();   // each title shows once per run
        [NonSerialized] private GUIStyle zoneStyle;

        private bool InkReady => inkHud != null && inkHud.panel && inkHud.bar && inkHud.serif && inkHud.serifBold;

        private void DrawHudPanel(Rect rect, Color fallback)
        {
            if (!InkReady)
            {
                DrawHudBox(rect, fallback);
                return;
            }
            // the textures carry a torn edge and a soft drop shadow outside the paper
            bool thin = rect.height < 40f;
            var tex = thin && inkHud.strip ? inkHud.strip : inkHud.panel;
            float padX = thin ? 8f : 13f, padY = thin ? 5f : 9f;
            var r = new Rect(rect.x - padX, rect.y - padY, rect.width + padX * 1.6f, rect.height + padY * 2f);
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
        }

        private void DrawHudBar(Rect rect, float fill, Color color, Color fallbackTrack)
        {
            fill = Mathf.Clamp01(fill);
            if (!InkReady)
            {
                DrawHudBox(rect, fallbackTrack);
                DrawHudBox(new Rect(rect.x, rect.y, rect.width * fill, rect.height), color);
                return;
            }
            float grow = Mathf.Max(5f, rect.height * 1.1f);
            var r = new Rect(rect.x - 3f, rect.y - grow * 0.5f, rect.width + 6f, rect.height + grow);
            var previous = GUI.color;
            GUI.color = new Color(HudInk.r, HudInk.g, HudInk.b, 0.2f * previous.a);
            GUI.DrawTexture(r, inkHud.bar, ScaleMode.StretchToFill, true);
            if (fill > 0.001f)
            {
                GUI.color = new Color(color.r, color.g, color.b, previous.a);
                GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, r.width * fill, r.height), inkHud.bar,
                    new Rect(0f, 0f, fill, 1f), true);
            }
            GUI.color = previous;
        }

        // the serif runs wider than the default font: shrink a line until it fits its rect
        private void FitHudLabel(Rect rect, string value)
        {
            if (!InkReady) return;
            while (hudLabel.fontSize > 10 && hudLabel.CalcSize(new GUIContent(value)).x > rect.width)
                hudLabel.fontSize--;
        }

        private void ApplyHudLabelStyle(bool bold)
        {
            if (InkReady)
            {
                hudLabel.font = bold ? inkHud.serifBold : inkHud.serif;
                hudLabel.fontStyle = FontStyle.Normal;
                hudLabel.normal.textColor = bold ? HudBlood : HudInk;
                return;
            }
            hudLabel.font = null;
            hudLabel.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            hudLabel.normal.textColor = bold ? new Color(0.96f, 0.82f, 0.61f) : new Color(0.92f, 0.91f, 0.95f);
        }

        private void DrawAreaTitle(Rect rect, string area)
        {
            if (!InkReady)
            {
                DrawHudLabel(rect, area, true);
                return;
            }
            int size = hudLabel.fontSize;
            hudLabel.fontSize = 19;
            hudLabel.font = inkHud.serifBold;
            hudLabel.fontStyle = FontStyle.Normal;
            hudLabel.normal.textColor = HudInk;
            GUI.Label(rect, area, hudLabel);
            hudLabel.fontSize = size;
        }

        // ---------------- zone title card

        private void TrackZone(string area)
        {
            if (string.IsNullOrEmpty(area) || area == zoneShown)
            {
                zonePending = null;
                return;
            }
            if (area != zonePending)
            {
                zonePending = area;
                zonePendingSince = Time.unscaledTime;
                return;
            }
            if (Time.unscaledTime - zonePendingSince < ZoneSettle) return;
            zoneShown = area;
            zonePending = null;
            if (!zonesSeen.Add(area)) return;
            zoneTitle = area;
            zoneStartedAt = Time.unscaledTime;
            Sfx.PlayUi("ZoneCard", 0.6f);
        }

        private static string ZoneEpigraph(string area)
        {
            switch (area)
            {
                case "Стартовая локация": return "берег, где всё началось";
                case "Хаб": return "здесь костёр не гаснет";
                case "Дорога к деревне": return "пепел несёт с востока";
                case "Пепельная деревня": return "здесь звонили к обедне";
                case "Площадь у колодца": return "вода пахнет железом";
                case "Арена босса у звонницы": return "колокол голоден";
                case "Дорога в следующие уровни": return "дальше — только хуже";
                default: return null;
            }
        }

        private void DrawZoneCard(float width, float height)
        {
            if (string.IsNullOrEmpty(zoneTitle) || StoryCardActive) return;
            DrawInkCard(width, height, zoneTitle, ZoneEpigraph(zoneTitle), null,
                Time.unscaledTime - zoneStartedAt, ZoneDuration, height * 0.3f, 44);
        }

        /// A brush swash dragged across the screen with a staggered serif title, a red rule
        /// and up to two italic lines underneath. Shared by zone titles, victory, chapter end and death.
        private void DrawInkCard(float width, float height, string heading, string line1, string line2,
            float t, float duration, float cy, int fontSize, bool onDark = false)
        {
            if (!InkReady || string.IsNullOrEmpty(heading)) return;
            if (t < 0f || t > duration) return;

            zoneStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(),
                wordWrap = false
            };
            float fadeOut = 1f - Mathf.Clamp01((t - (duration - 0.5f)) / 0.5f);
            var previous = GUI.color;

            // title letters, measured one by one so they can be spaced and staggered
            string title = heading.ToUpperInvariant();
            zoneStyle.font = inkHud.serifBold;
            zoneStyle.fontSize = fontSize;
            float settle = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.15f) / 0.7f));
            float spacing = Mathf.Lerp(16f, 7f, settle) * fontSize / 44f;
            var widths = new float[title.Length];
            float textWidth = 0f;
            for (int i = 0; i < title.Length; i++)
            {
                widths[i] = zoneStyle.CalcSize(new GUIContent(title[i].ToString())).x;
                if (title[i] == ' ') widths[i] = 16f * fontSize / 44f;
                textWidth += widths[i] + (i < title.Length - 1 ? spacing : 0f);
            }

            float swashW = Mathf.Min(width - 40f, Mathf.Max(560f, textWidth + 260f));
            float swashH = swashW * 0.17f;
            var swash = new Rect((width - swashW) * 0.5f, cy - swashH * 0.5f, swashW, swashH);

            // the brush stroke is dragged across from the left, then dries out
            float reveal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.35f));
            if (inkHud.swash && reveal > 0f)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.94f * fadeOut * previous.a);
                GUI.DrawTextureWithTexCoords(new Rect(swash.x, swash.y, swash.width * reveal, swash.height),
                    inkHud.swash, new Rect(0f, 0f, reveal, 1f), true);
            }

            float x = (width - textWidth) * 0.5f;
            float half = fontSize * 0.68f;
            for (int i = 0; i < title.Length; i++)
            {
                float local = Mathf.Clamp01((t - 0.18f - i * 0.025f) / 0.22f);
                if (local > 0f)
                {
                    float drop = (1f - local) * -10f;
                    GUI.color = new Color(HudPaper.r, HudPaper.g, HudPaper.b, local * fadeOut * previous.a);
                    GUI.Label(new Rect(x, cy - half + drop, widths[i] + 4f, half * 2f), title[i].ToString(), zoneStyle);
                }
                x += widths[i] + spacing;
            }

            // red rule and italic lines in ink underneath
            float under = Mathf.Clamp01((t - 0.55f) / 0.3f) * fadeOut;
            if (inkHud.rule && under > 0f)
            {
                float ruleW = Mathf.Max(220f, textWidth * 0.75f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.5f) / 0.35f));
                GUI.color = new Color(1f, 1f, 1f, under * previous.a);
                GUI.DrawTexture(new Rect((width - ruleW) * 0.5f, swash.yMax - 4f, ruleW, 12f), inkHud.rule,
                    ScaleMode.StretchToFill, true);
            }
            if (inkHud.serifItalic && under > 0f)
            {
                zoneStyle.font = inkHud.serifItalic;
                zoneStyle.fontSize = 19;
                zoneStyle.alignment = TextAnchor.MiddleCenter;
                Color lineInk = onDark ? HudPaper : HudInk;
                GUI.color = new Color(lineInk.r, lineInk.g, lineInk.b, under * previous.a);
                if (!string.IsNullOrEmpty(line1)) GUI.Label(new Rect(0f, swash.yMax + 8f, width, 28f), line1, zoneStyle);
                float under2 = Mathf.Clamp01((t - 0.9f) / 0.3f) * fadeOut;
                if (!string.IsNullOrEmpty(line2) && under2 > 0f)
                {
                    zoneStyle.font = inkHud.serifBold;
                    Color accent = onDark ? new Color(0.85f, 0.32f, 0.3f) : HudBlood;
                    GUI.color = new Color(accent.r, accent.g, accent.b, under2 * previous.a);
                    GUI.Label(new Rect(0f, swash.yMax + 36f, width, 28f), line2, zoneStyle);
                }
                zoneStyle.alignment = TextAnchor.MiddleLeft;
            }
            GUI.color = previous;
        }
    }
}
