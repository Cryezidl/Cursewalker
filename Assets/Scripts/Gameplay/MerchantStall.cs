using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TCT.Gameplay
{
    /// <summary>
    /// Hub weapon merchant: idles, turns to face the hero, mutters when the hero comes near,
    /// shows an ink "E" prompt and opens the ink-styled shop window.
    /// </summary>
    public sealed class MerchantStall : MonoBehaviour
    {
        [Serializable]
        internal struct WeaponIcon
        {
            public WeaponDefinition weapon;
            public Texture2D icon;
        }

        [Serializable]
        internal sealed class Look
        {
            public Font serif, serifBold, serifItalic;
            public Texture2D sheet, card, button, buttonHover, buttonOff, scrap, coin, key, underline, vignette;
            public Texture2D portrait;
            public WeaponIcon[] icons = Array.Empty<WeaponIcon>();

            public Texture2D IconFor(WeaponDefinition weapon)
            {
                foreach (var entry in icons)
                    if (entry.weapon == weapon && entry.icon) return entry.icon;
                return weapon ? weapon.inventoryIcon : null;
            }
        }

        [Header("Parts")]
        [SerializeField] private Transform figure;
        [SerializeField] private Transform body;
        [SerializeField] private Transform head;
        [SerializeField] private Transform lantern;
        [SerializeField] private SpriteRenderer glow;
        [SerializeField] private Transform speechAnchor;

        [Header("Interaction")]
        [SerializeField, Min(0.5f)] private float talkRange = 1.7f;
        [SerializeField, Min(0.5f)] private float noticeRange = 3.2f;

        [Header("Ink look")]
        [SerializeField] private Look look = new();

        internal string MerchantName => "Ольдрих";
        internal string MerchantTitle => "торговец сталью";
        internal Look Style => look;

        private static readonly string[] Greetings =
        {
            "Подойди, путник. Сталь не снимет проклятие… но отсрочит.",
            "Опять живой? Значит, клинок ещё держит.",
            "У меня есть то, что режет плоть. И то, что под ней.",
            "Не стой на ветру. Мёртвые слышат звон монет.",
        };
        private static readonly string[] Farewells =
        {
            "Возвращайся. Если сможешь.",
            "Ступай. Я подожду.",
            "Деревня голодна. Не корми её собой.",
        };
        private static readonly string[] Bought =
        {
            "Хороший выбор. Она голодна.",
            "Носи осторожно. Прежний хозяин не смог.",
            "Серебро к серебру. Ступай.",
        };
        private static readonly string[] Sharpened =
        {
            "Заточил. Теперь и кость поддастся.",
            "Острее. Как память, когда она вернётся.",
            "Слышишь, как поёт? Это хорошая сталь.",
        };
        private static readonly string[] Broke =
        {
            "Без серебра я глух.",
            "Принеси ещё серебра. Деревня его не жалеет.",
        };
        internal static readonly string[] ShopIdle =
        {
            "Смотри. Трогать — за серебро.",
            "Всё, что здесь висит, уже кого-то убило.",
            "Выбирай не спеша. Ночь длинная.",
        };

        private DemoExpedition hero;
        private ExpeditionMenu menu;
        private Vector3 bodyScale, glowScale, figureScale;
        private Color glowColor;
        private float facing = 1f, facingTarget = 1f, headAngle, wantTurnSince = -1f;
        private bool wasNear, wasNoticed;
        private float promptAlpha, lastGreeting = -99f;
        private string speech;
        private float speechStart, speechUntil;
        [NonSerialized] private GUIStyle speechStyle, promptStyle, keyStyle;

        internal bool HeroInRange =>
            hero && !hero.GetComponent<ArenaFighter>().Defeated &&
            Mathf.Abs(hero.transform.position.x - transform.position.x) < talkRange &&
            Mathf.Abs(hero.transform.position.y - transform.position.y) < 2.2f;

        private void Awake()
        {
            hero = FindAnyObjectByType<DemoExpedition>();
            if (hero) menu = hero.GetComponent<ExpeditionMenu>();
            if (body) bodyScale = body.localScale;
            if (glow)
            {
                glowScale = glow.transform.localScale;
                glowColor = glow.color;
            }
            if (figure)
            {
                figureScale = figure.localScale;
                facing = facingTarget = 1f;
            }
        }

        private void Update()
        {
            float t = Time.time;
            Animate(t);
            if (!hero) return;

            float dx = hero.transform.position.x - transform.position.x;
            bool noticed = Mathf.Abs(dx) < noticeRange;
            bool near = HeroInRange;
            // The art faces left at positive scale. Turn only once the hero is clearly on the other
            // side for a moment, so running past does not make him flicker back and forth.
            float wanted = dx < -0.35f ? 1f : dx > 0.35f ? -1f : facingTarget;
            if (!noticed || wanted == facingTarget) wantTurnSince = -1f;
            else if (wantTurnSince < 0f) wantTurnSince = Time.time;
            else if (Time.time - wantTurnSince > 0.3f)
            {
                facingTarget = wanted;
                wantTurnSince = -1f;
            }

            bool shopOpen = menu && menu.MerchantOpen;
            promptAlpha = Mathf.MoveTowards(promptAlpha, near && !shopOpen ? 1f : 0f, Time.unscaledDeltaTime * 5f);

            if (near && !wasNear && Time.time - lastGreeting > 12f && !shopOpen)
            {
                lastGreeting = Time.time;
                Say(Pick(Greetings));
            }
            else if (!noticed && wasNoticed && Time.time - lastGreeting < 40f)
                Say(Pick(Farewells));
            wasNear = near;
            wasNoticed = noticed;

            if (!near || shopOpen || !menu || menu.BlocksGameplay) return;
            var keys = Keyboard.current;
            if (keys != null && keys.fKey.wasPressedThisFrame)
            {
                speechUntil = 0f;
                menu.OpenMerchant(this);
            }
        }

        private void Animate(float t)
        {
            // Turn to face the hero: squash through zero width like a paper cut-out.
            if (figure)
            {
                facing = facingTarget;
                figure.localScale = new Vector3(figureScale.x * facing, figureScale.y, figureScale.z);
            }
            if (body)
            {
                float breathe = Mathf.Sin(t * 1.7f) * 0.012f + Mathf.Sin(t * 0.63f) * 0.005f;
                body.localScale = new Vector3(bodyScale.x * (1f - breathe * 0.5f), bodyScale.y * (1f + breathe), bodyScale.z);
            }
            if (head)
            {
                float target = wasNear ? -7f : 0f;
                headAngle = Mathf.Lerp(headAngle, target, 1f - Mathf.Exp(-Time.deltaTime * 3f));
                float sway = Mathf.Sin(t * 0.9f) * 2.2f + Mathf.Sin(t * 2.3f) * 0.6f;
                head.localRotation = Quaternion.Euler(0, 0, -(headAngle + sway));
            }
            if (lantern)
            {
                float swing = Mathf.Sin(t * 1.3f) * 5f + Mathf.Sin(t * 3.1f + 1f) * 1.5f;
                lantern.localRotation = Quaternion.Euler(0, 0, swing);
            }
            if (glow)
            {
                float flicker = 0.82f + Mathf.PerlinNoise(t * 3.3f, 0.4f) * 0.28f + Mathf.Sin(t * 17f) * 0.03f;
                var c = glowColor;
                c.a *= flicker;
                glow.color = c;
                glow.transform.localScale = glowScale * (0.94f + flicker * 0.08f);
            }
        }

        internal void Say(string line)
        {
            speech = line;
            speechStart = Time.unscaledTime;
            speechUntil = speechStart + 1.4f + line.Length * 0.055f;
        }

        internal string ReactToPurchase(bool ok) => ok ? Pick(Bought) : Pick(Broke);
        internal string ReactToUpgrade(bool ok) => ok ? Pick(Sharpened) : Pick(Broke);

        internal void OnShopClosed()
        {
            lastGreeting = Time.time;
            Say(Pick(Farewells));
        }

        internal static string Pick(string[] lines) => lines[UnityEngine.Random.Range(0, lines.Length)];

        // ------------------------------------------------------------------ world-space ink prompt & speech
        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            var cam = Camera.main;
            if (!cam || (menu && menu.BlocksGameplay)) return;
            Vector3 anchor = speechAnchor ? speechAnchor.position : transform.position + Vector3.up * 1.9f;
            Vector3 sp = cam.WorldToScreenPoint(anchor);
            if (sp.z < 0) return;
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f) * 1.15f;
            var pos = new Vector2(sp.x, Screen.height - sp.y);

            EnsureStyles();
            float now = Time.unscaledTime;
            if (speech != null && now < speechUntil)
            {
                float fade = Mathf.Clamp01((speechUntil - now) / 0.35f) * Mathf.Clamp01((now - speechStart) / 0.2f);
                int shown = Mathf.Clamp(Mathf.FloorToInt((now - speechStart) * 38f), 0, speech.Length);
                DrawSpeech(pos, scale, speech.Substring(0, shown), fade);
            }
            else if (promptAlpha > 0.01f)
                DrawPrompt(pos + new Vector2(40 * scale, -30 * scale), scale, promptAlpha);
        }

        private void EnsureStyles()
        {
            if (speechStyle != null) return;
            speechStyle = new GUIStyle
            {
                font = look.serifItalic ? look.serifItalic : look.serif,
                fontSize = 26,
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.1f, 0.07f, 0.09f) },
            };
            promptStyle = new GUIStyle(speechStyle)
            {
                font = look.serifBold ? look.serifBold : look.serif,
                fontStyle = FontStyle.Normal,
                wordWrap = false,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.1f, 0.07f, 0.09f) },
            };
            keyStyle = new GUIStyle(promptStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.86f, 0.8f, 0.76f) },
            };
        }

        private void DrawSpeech(Vector2 pos, float scale, string text, float alpha)
        {
            float w = 400 * scale, h = 132 * scale;
            var rect = new Rect(pos.x - w / 2, pos.y - h - 6 * scale, w, h);
            var prev = GUI.color;
            GUI.color = new Color(1, 1, 1, alpha);
            if (look.scrap) GUI.DrawTexture(rect, look.scrap, ScaleMode.StretchToFill, true);
            speechStyle.fontSize = Mathf.RoundToInt(21 * scale);
            var c = speechStyle.normal.textColor;
            c.a = alpha;
            speechStyle.normal.textColor = c;
            GUI.Label(new Rect(rect.x + 26 * scale, rect.y + 10 * scale, w - 52 * scale, h - 44 * scale), text, speechStyle);
            GUI.color = prev;
        }

        private void DrawPrompt(Vector2 pos, float scale, float alpha)
        {
            float k = 58 * scale * (0.85f + 0.15f * alpha);
            float bob = Mathf.Sin(Time.unscaledTime * 3f) * 3f * scale;
            var keyRect = new Rect(pos.x - 96 * scale, pos.y - k / 2 + bob, k, k);
            var prev = GUI.color;
            GUI.color = new Color(1, 1, 1, alpha);
            if (look.underline)
                GUI.DrawTexture(new Rect(keyRect.xMax - 4 * scale, keyRect.center.y + 8 * scale, 150 * scale, 18 * scale),
                    look.underline, ScaleMode.StretchToFill, true, 0, new Color(1, 1, 1, alpha * 0.85f), 0, 0);
            if (look.key) GUI.DrawTexture(keyRect, look.key, ScaleMode.StretchToFill, true);
            keyStyle.fontSize = Mathf.RoundToInt(30 * scale);
            promptStyle.fontSize = Mathf.RoundToInt(22 * scale);
            SetAlpha(keyStyle, alpha);
            SetAlpha(promptStyle, alpha);
            GUI.Label(new Rect(keyRect.x, keyRect.y - 2 * scale, keyRect.width, keyRect.height), "F", keyStyle);
            GUI.Label(new Rect(keyRect.xMax + 8 * scale, keyRect.y - 6 * scale, 170 * scale, keyRect.height), "Торговать", promptStyle);
            GUI.color = prev;
        }

        private static void SetAlpha(GUIStyle style, float a)
        {
            var c = style.normal.textColor;
            c.a = a;
            style.normal.textColor = c;
        }
    }
}
