using UnityEngine;

namespace TCT.Gameplay
{
    /// Shared brush-ink look for the IMGUI menus (pause, title, inventory, curse trees).
    /// Lives in Resources so the title scene and the game scene both find it.
    [CreateAssetMenu(menuName = "Cursewalker/Ink UI Skin")]
    public sealed class InkUiSkin : ScriptableObject
    {
        public Font serif, serifBold, serifItalic;
        public Texture2D sheet, card, slot, button, buttonHover, buttonOff, underline, vignette, swash, rule, bar, blot;

        public static readonly Color Paper = new(0.87f, 0.83f, 0.79f);
        public static readonly Color PaperDark = new(0.74f, 0.69f, 0.66f);
        public static readonly Color Ink = new(0.10f, 0.075f, 0.085f);
        public static readonly Color InkSoft = new(0.30f, 0.25f, 0.26f);
        public static readonly Color Blood = new(0.50f, 0.07f, 0.10f);
        public static readonly Color BloodBright = new(0.72f, 0.14f, 0.16f);
        public static readonly Color Night = new(0.035f, 0.025f, 0.03f);

        private static InkUiSkin cached;
        private static bool looked;

        public static InkUiSkin Get()
        {
            if (!looked || !cached)
            {
                cached = Resources.Load<InkUiSkin>("InkUiSkin");
                looked = true;
            }
            return cached;
        }

        public bool Ready => sheet && button && serif && serifBold;

        public GUIStyle ButtonStyle(int size)
        {
            var style = new GUIStyle(GUI.skin.button)
            {
                font = serifBold, fontSize = size, alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(0, 0, 0, 0), padding = new RectOffset(16, 16, 5, 5),
                normal = { background = button, textColor = Paper },
                hover = { background = buttonHover, textColor = Paper },
                active = { background = buttonHover, textColor = new Color(1f, 0.93f, 0.88f) },
                focused = { background = button, textColor = Paper },
                onNormal = { background = buttonHover, textColor = Paper },
                onHover = { background = buttonHover, textColor = Paper }
            };
            return style;
        }

        public void DrawPanel(Rect rect, float alpha = 1f, float overhang = 14f)
        {
            if (!sheet || Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha * previous.a);
            // the sheet carries a torn edge and an inner frame: let them overhang the content
            sheetStyle ??= new GUIStyle { normal = { background = sheet }, border = new RectOffset(70, 70, 70, 70) };
            sheetStyle.Draw(new Rect(rect.x - overhang, rect.y - overhang * 0.85f, rect.width + overhang * 2f,
                rect.height + overhang * 1.7f), false, false, false, false);
            GUI.color = previous;
        }

        [System.NonSerialized] private GUIStyle sheetStyle, cardStyle;

        public void DrawCard(Rect rect, Color tint)
        {
            if (!card || Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            GUI.color = new Color(tint.r, tint.g, tint.b, tint.a * previous.a);
            // nine-sliced so tall slots keep a thin dry edge instead of a stretched one
            cardStyle ??= new GUIStyle { normal = { background = slot ? slot : card }, border = new RectOffset(28, 28, 28, 28) };
            cardStyle.Draw(rect, false, false, false, false);
            GUI.color = previous;
        }

        public void DrawBackdrop(Rect screen, bool title)
        {
            if (Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            GUI.color = title ? Night : new Color(Night.r, Night.g, Night.b, 0.72f);
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            if (vignette)
            {
                GUI.color = new Color(1f, 1f, 1f, title ? 1f : 0.8f);
                GUI.DrawTexture(screen, vignette, ScaleMode.StretchToFill, true);
            }
            GUI.color = previous;
        }

        public void DrawRule(Rect rect, Color tint)
        {
            if (!rule || Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, rule, ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }

        public void DrawUnderline(Rect rect, Color tint)
        {
            if (!underline || Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, underline, ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }
    }
}
