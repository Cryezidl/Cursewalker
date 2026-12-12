using System;
using UnityEngine;

namespace TCT.Gameplay
{
    /// <summary>The merchant's shop drawn as an ink sheet: portrait and talk on the left, wares on the right.</summary>
    internal sealed partial class MerchantShopWindow
    {
        private const float W = 1100f, H = 646f;
        private static readonly Color Ink = new(0.10f, 0.07f, 0.09f);
        private static readonly Color Faded = new(0.32f, 0.26f, 0.28f);
        private static readonly Color Blood = new(0.45f, 0.10f, 0.13f);
        private static readonly Color PaperText = new(0.90f, 0.86f, 0.82f);

        private static readonly System.Globalization.CultureInfo Ru = new("ru-RU");

        private enum Page { Wares, Sharpen, Curses }

        private readonly MerchantStall merchant;
        private readonly MerchantStall.Look look;
        private GUIStyle text;
        private Page page;
        private int weaponIndex;
        private string quote;
        private float quoteStart, openedAt;
        private WeaponDefinition stampWeapon;
        private int stampRow = -1;
        private float stampAt = -9f;
        private Vector2 scroll, sharpenScroll;

        public MerchantStall Owner => merchant;

        public MerchantShopWindow(MerchantStall merchant, ExpeditionMenu menu)
        {
            this.merchant = merchant;
            this.menu = menu;
            look = merchant.Style;
        }

        public void Opened(DemoExpedition expedition)
        {
            page = Page.Wares;
            BackFromCurseTree();
            curseScroll = Vector2.zero;
            openedAt = Time.unscaledTime;
            stampRow = -1;
            stampWeapon = null;
            weaponIndex = Mathf.Max(0, IndexOf(expedition.OwnedWeapons, expedition.Equipped));
            Talk(MerchantStall.Pick(MerchantStall.ShopIdle));
        }

        public void TogglePage() => SetPage(page switch
        {
            Page.Wares => Page.Sharpen,
            Page.Sharpen => Page.Curses,
            _ => Page.Wares,
        });

        private void SetPage(Page next)
        {
            if (page == next) return;
            BackFromCurseTree();
            page = next;
        }

        private void Talk(string line)
        {
            quote = line;
            quoteStart = Time.unscaledTime;
        }

        public void Draw(DemoExpedition expedition, Action close)
        {
            text ??= new GUIStyle { richText = false, clipping = TextClipping.Clip };
            float now = Time.unscaledTime;
            float intro = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - openedAt) / 0.25f));

            GUI.depth = -60;
            Tex(new Rect(0, 0, Screen.width, Screen.height), look.vignette, new Color(1, 1, 1, 0.92f * intro), ScaleMode.StretchToFill);

            var previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / (W + 40), Screen.height / (H + 40));
            float drop = (1f - intro) * 40f;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - W * scale) / 2, (Screen.height - H * scale) / 2 + drop * scale),
                Quaternion.identity, new Vector3(scale, scale, 1));
            var prevColor = GUI.color;
            GUI.color = new Color(1, 1, 1, intro);
            try
            {
                Tex(new Rect(0, 0, W, H), look.sheet, Color.white, ScaleMode.StretchToFill);
                DrawMerchantColumn(now);
                DrawTabs(expedition);
                switch (page)
                {
                    case Page.Wares: DrawWares(expedition, now); break;
                    case Page.Sharpen: DrawSharpening(expedition, now); break;
                    case Page.Curses: DrawCurses(expedition); break;
                }
                DrawFooter(close);
            }
            finally
            {
                GUI.color = prevColor;
                GUI.matrix = previous;
            }
        }

        // ------------------------------------------------------------------ left column
        private void DrawMerchantColumn(float now)
        {
            if (look.portrait)
            {
                float breathe = Mathf.Sin(now * 1.7f) * 2f;
                Tex(new Rect(68, 50 - breathe, 270, 262 + breathe), look.portrait, Color.white, ScaleMode.ScaleToFit);
            }
            Tex(new Rect(56, 362, 290, 22), look.underline, new Color(1, 1, 1, 0.9f), ScaleMode.StretchToFill);
            Label(new Rect(60, 320, 290, 44), merchant.MerchantName, 36, Ink, look.serifBold, TextAnchor.MiddleCenter);
            Label(new Rect(60, 382, 290, 28), merchant.MerchantTitle, 19, Faded, look.serifItalic, TextAnchor.MiddleCenter);

            if (string.IsNullOrEmpty(quote)) return;
            int shown = Mathf.Clamp(Mathf.FloorToInt((now - quoteStart) * 40f), 0, quote.Length);
            Label(new Rect(66, 418, 278, 150), "«" + quote.Substring(0, shown) + (shown >= quote.Length ? "»" : ""),
                20, Ink, look.serifItalic, TextAnchor.UpperCenter, true);

            // brush divider between the columns
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(90f, new Vector2(378, 320));
            Tex(new Rect(378 - 270, 310, 540, 20), look.underline, new Color(1, 1, 1, 0.75f), ScaleMode.StretchToFill);
            GUI.matrix = m;
        }

        private void DrawTabs(DemoExpedition expedition)
        {
            if (TabButton(new Rect(410, 40, 107, 46), "Товар", page == Page.Wares)) SetPage(Page.Wares);
            if (TabButton(new Rect(530, 40, 130, 46), "Заточка", page == Page.Sharpen)) SetPage(Page.Sharpen);
            if (TabButton(new Rect(675, 40, 156, 46), "Проклятия", page == Page.Curses)) SetPage(Page.Curses);
            Tex(new Rect(916, 48, 30, 30), look.coin, Color.white, ScaleMode.ScaleToFit);
            Label(new Rect(833, 44, 77, 38), "Серебро", 19, Faded, look.serifItalic, TextAnchor.MiddleRight);
            string balance = expedition.SilverBalance.ToString("N0", Ru);
            int balanceSize = balance.Length switch { <= 5 => 26, <= 7 => 21, <= 9 => 18, _ => 14 };
            Label(new Rect(952, 42, 94, 40), balance, balanceSize, Ink, look.serifBold);
        }

        private bool TabButton(Rect r, string title, bool active)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Color color = active ? Ink : hover ? Blood : Faded;
            Label(r, title, 30, color, look.serifBold);
            if (active)
                Tex(new Rect(r.x - 6, r.yMax - 8, r.width - 10, 16), look.underline, Color.white, ScaleMode.StretchToFill);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // ------------------------------------------------------------------ wares
        private void DrawWares(DemoExpedition expedition, float now)
        {
            var stock = expedition.ShopStock;
            int count = 0;
            foreach (var w in stock) if (w) count++;
            if (count == 0)
            {
                Label(new Rect(410, 250, 640, 60), "Стойка пуста. Приходи позже.", 24, Faded, look.serifItalic, TextAnchor.MiddleCenter);
                return;
            }

            var view = new Rect(400, 104, 664, 470);
            scroll = GUI.BeginScrollView(view, scroll, new Rect(0, 0, 640, Mathf.Max(470, count * 142)), GUIStyle.none, GUIStyle.none);
            int row = 0;
            foreach (var weapon in stock)
            {
                if (!weapon) continue;
                float y = row * 142;
                var card = new Rect(0, y, 650, 132);
                Tex(card, look.card, Color.white, ScaleMode.StretchToFill);
                Tex(new Rect(14, y + 12, 108, 108), look.IconFor(weapon), Color.white, ScaleMode.ScaleToFit);
                Label(new Rect(134, y + 14, 330, 34), weapon.displayName, 26, Ink, look.serifBold);
                Label(new Rect(134, y + 50, 330, 76), weapon.description, 16, Faded, look.serif, TextAnchor.UpperLeft, true);

                bool owned = expedition.OwnsWeapon(weapon);
                if (owned)
                {
                    Label(new Rect(470, y + 20, 166, 34), "уже твоё", 20, Faded, look.serifItalic, TextAnchor.MiddleCenter);
                    if (InkButton(new Rect(474, y + 64, 160, 50), "Заточить", true))
                    {
                        weaponIndex = Mathf.Max(0, IndexOf(expedition.OwnedWeapons, weapon));
                        SetPage(Page.Sharpen);
                    }
                }
                else
                {
                    var price = weapon.price;
                    Tex(new Rect(492, y + 22, 26, 26), look.coin, Color.white, ScaleMode.ScaleToFit);
                    Label(new Rect(524, y + 16, 110, 38), price.amount.ToString("N0", Ru), 26, Ink, look.serifBold);
                    bool canBuy = expedition.CanUseWeaponServices && expedition.CanAfford(price);
                    if (InkButton(new Rect(474, y + 64, 160, 50), canBuy ? "Купить" : "Мало серебра", canBuy))
                    {
                        bool ok = expedition.TryBuyWeapon(weapon);
                        Talk(merchant.ReactToPurchase(ok));
                        if (ok) Stamp(weapon, row);
                    }
                    else if (!canBuy && Clicked(new Rect(474, y + 64, 160, 50)))
                        Talk(merchant.ReactToPurchase(false));
                }
                DrawStamp(weapon, row, y, now);
                row++;
            }
            GUI.EndScrollView();
        }

        private void Stamp(WeaponDefinition weapon, int row)
        {
            stampWeapon = weapon;
            stampRow = row;
            stampAt = Time.unscaledTime;
        }

        private void DrawStamp(WeaponDefinition weapon, int row, float y, float now)
        {
            if (weapon != stampWeapon || row != stampRow) return;
            float t = now - stampAt;
            if (t > 2.4f) return;
            float pop = t < 0.12f ? Mathf.Lerp(1.8f, 1f, t / 0.12f) : 1f;
            float alpha = Mathf.Clamp01((2.4f - t) / 0.5f);
            var center = new Vector2(400, y + 66);
            var m = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), center);
            GUIUtility.RotateAroundPivot(-9f, center);
            Tex(new Rect(center.x - 110, center.y - 40, 220, 80), look.buttonHover, new Color(1, 1, 1, alpha * 0.95f), ScaleMode.StretchToFill);
            Label(new Rect(center.x - 110, center.y - 40, 220, 80), "Куплено", 30, new Color(PaperText.r, PaperText.g, PaperText.b, alpha),
                look.serifBold, TextAnchor.MiddleCenter);
            GUI.matrix = m;
        }

        // ------------------------------------------------------------------ sharpening
        private void DrawSharpening(DemoExpedition expedition, float now)
        {
            var owned = expedition.OwnedWeapons;
            if (owned.Count == 0) return;
            weaponIndex = Mathf.Clamp(weaponIndex, 0, owned.Count - 1);
            var weapon = owned[weaponIndex];
            var progress = expedition.ProgressFor(weapon);

            Tex(new Rect(408, 102, 64, 64), look.IconFor(weapon), Color.white, ScaleMode.ScaleToFit);
            Label(new Rect(480, 106, 420, 40), weapon.displayName, 28, Ink, look.serifBold);
            Label(new Rect(480, 140, 420, 26), weapon == expedition.Equipped ? "в руке" : "в сумке", 17, Faded, look.serifItalic);
            if (owned.Count > 1)
            {
                if (ArrowButton(new Rect(940, 108, 50, 50), "‹")) weaponIndex = (weaponIndex + owned.Count - 1) % owned.Count;
                if (ArrowButton(new Rect(996, 108, 50, 50), "›")) weaponIndex = (weaponIndex + 1) % owned.Count;
            }

            // Rows follow the shared weapon tree (same branches and prices as the inventory menu).
            var rows = new System.Collections.Generic.List<WeaponUpgrade>
            {
                WeaponUpgrade.Damage, WeaponUpgrade.CriticalChance, WeaponUpgrade.Execution, WeaponUpgrade.Loot,
                WeaponUpgrade.Tempering
            };
            if (weapon.Ability != WeaponAbility.None)
            {
                rows.Add(WeaponUpgrade.Unique);
                rows.Add(WeaponUpgrade.Ability);
            }
            var view = new Rect(400, 170, 664, 380);
            sharpenScroll = GUI.BeginScrollView(view, sharpenScroll, new Rect(0, 0, 640, rows.Count * rowH), GUIStyle.none, GUIStyle.none);
            for (int i = 0; i < rows.Count; i++)
                Upgrade(expedition, weapon, progress, i * rowH, rows[i]);
            GUI.EndScrollView();
            if (rows.Count * rowH > view.height)
                Label(new Rect(700, 142, 350, 24), "колесо мыши — ещё ↓", 14, Faded, look.serifItalic, TextAnchor.MiddleRight);
        }

        private static string Title(WeaponDefinition weapon, WeaponUpgrade upgrade) => upgrade switch
        {
            WeaponUpgrade.Damage => "Урон",
            WeaponUpgrade.CriticalChance => "Крит",
            WeaponUpgrade.Execution => "Казнь",
            WeaponUpgrade.Loot => "Добыча",
            WeaponUpgrade.Tempering => "Закалка",
            WeaponUpgrade.Unique => weapon.Ability == WeaponAbility.Hook ? "Жатва" : "Разгон",
            _ => weapon.Ability == WeaponAbility.Hook ? "Хук" : "Удар в рывке",
        };

        private static string Effect(WeaponDefinition weapon, WeaponProgression p, WeaponUpgrade upgrade) => upgrade switch
        {
            WeaponUpgrade.Damage => $"Сейчас  {p.Damage(weapon):0.#} урона",
            WeaponUpgrade.CriticalChance => $"Шанс  {p.CriticalChance(weapon):0%}   ·   урон ×{p.CriticalMultiplier():0.##}",
            WeaponUpgrade.Execution => $"Добить раненого (<25%)  {p.ExecutionChance(weapon):0%}",
            WeaponUpgrade.Loot => $"Двойное серебро  {p.DoubleSilverChance(weapon):0%}",
            WeaponUpgrade.Tempering => $"×{WeaponProgression.TemperingMultiplier:0.##} к урону · нужно {WeaponProgression.RequiredCommonLevels} общих уровней",
            WeaponUpgrade.Unique => weapon.Ability == WeaponAbility.Hook
                ? $"×{p.HarvestMultiplier(weapon):0.##} крови за добивание"
                : $"×{p.DashDamageMultiplier(weapon):0.##} урона в рывке",
            _ => weapon.Ability == WeaponAbility.Hook ? "Коса стягивает и оглушает врагов" : "Клинок режет всех на пути рывка",
        };

        private const float rowH = 82f;

        private void Upgrade(DemoExpedition expedition, WeaponDefinition weapon, WeaponProgression progress, float y, WeaponUpgrade upgrade)
        {
            var curve = weapon.UpgradeCurve(upgrade);
            int level = progress.Level(upgrade);
            bool maxed = level >= curve.maxLevel;
            bool ready = progress.MeetsPrerequisites(upgrade);
            int price = expedition.UpgradePrice(weapon, upgrade, out bool discounted);
            Tex(new Rect(0, y, 650, rowH - 6), look.card, Color.white, ScaleMode.StretchToFill);
            Label(new Rect(20, y + 6, 240, 32), Title(weapon, upgrade), 23, ready ? Ink : Faded, look.serifBold);
            Label(new Rect(20, y + 40, 400, 28), Effect(weapon, progress, upgrade), 15, Faded, look.serif);

            if (curve.maxLevel > 1)
                for (int i = 0; i < curve.maxLevel; i++)
                    Tex(new Rect(250 + i * 19, y + 15, 15, 15), look.key, new Color(1, 1, 1, i < level ? 1f : 0.2f), ScaleMode.StretchToFill);

            if (maxed)
            {
                Label(new Rect(470, y + 14, 160, 48), upgrade == WeaponUpgrade.Ability ? "открыто" :
                    upgrade == WeaponUpgrade.Tempering ? "закалено" : "предел", 21, Blood, look.serifItalic, TextAnchor.MiddleCenter);
                return;
            }
            if (!ready)
            {
                Label(new Rect(430, y + 14, 200, 48), upgrade == WeaponUpgrade.Unique ? "нужна закалка" : "мало общих уровней",
                    17, Faded, look.serifItalic, TextAnchor.MiddleCenter);
                return;
            }
            Tex(new Rect(382, y + 26, 22, 22), look.coin, Color.white, ScaleMode.ScaleToFit);
            Label(new Rect(408, y + 20, 70, 34), price.ToString("N0", Ru), 21, discounted ? Blood : Ink, look.serifBold);
            bool canBuy = expedition.CanUseWeaponServices && expedition.SilverBalance >= price;
            var b = new Rect(480, y + 14, 150, 48);
            if (InkButton(b, canBuy ? (upgrade == WeaponUpgrade.Tempering ? "Закалить" : "Точить") : "Мало серебра", canBuy))
                Talk(merchant.ReactToUpgrade(expedition.TryUpgradeWeapon(weapon, upgrade)));
            else if (!canBuy && Clicked(b))
                Talk(merchant.ReactToUpgrade(false));
        }

        // ------------------------------------------------------------------ footer & widgets
        private void DrawFooter(Action close)
        {
            string keys = page == Page.Curses && activeCurse
                ? "Esc — назад        F — уйти        Tab — сменить вкладку"
                : "Esc / F — уйти        Tab — сменить вкладку";
            Label(new Rect(70, 566, 680, 30), keys, 17, Faded, look.serifItalic);
            if (InkButton(new Rect(892, 556, 150, 48), "Уйти", true)) close();
        }

        private bool InkButton(Rect r, string title, bool enabled)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            var tex = !enabled ? look.buttonOff : hover ? look.buttonHover : look.button;
            var draw = hover ? new Rect(r.x - 3, r.y - 2, r.width + 6, r.height + 4) : r;
            Tex(draw, tex, Color.white, ScaleMode.StretchToFill);
            Label(r, title, title.Length > 9 ? 17 : 22, enabled ? PaperText : Faded, look.serifBold, TextAnchor.MiddleCenter);
            if (!enabled) return false;
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private bool ArrowButton(Rect r, string glyph)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Label(r, glyph, 44, hover ? Blood : Ink, look.serifBold, TextAnchor.MiddleCenter);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private static bool Clicked(Rect r) =>
            Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition);

        private void Label(Rect r, string value, int size, Color color, Font font,
            TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false)
        {
            text.font = font ? font : look.serif;
            text.fontSize = size;
            text.alignment = align;
            text.wordWrap = wrap;
            color.a *= GUI.color.a;
            text.normal.textColor = color;
            GUI.Label(r, value ?? "", text);
        }

        private static void Tex(Rect r, Texture2D tex, Color tint, ScaleMode mode)
        {
            if (!tex || Event.current.type != EventType.Repaint) return;
            var prev = GUI.color;
            GUI.color = new Color(tint.r, tint.g, tint.b, tint.a * prev.a);
            GUI.DrawTexture(r, tex, mode, true);
            GUI.color = prev;
        }

        private static int IndexOf(System.Collections.Generic.IReadOnlyList<WeaponDefinition> list, WeaponDefinition w)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == w) return i;
            return -1;
        }
    }
}
