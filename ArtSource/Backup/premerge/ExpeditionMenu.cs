using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TCT.Gameplay
{
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DemoExpedition))]
    public sealed class ExpeditionMenu : MonoBehaviour
    {
        private enum Tab { Inventory, Shop, Demons }

        private const float Width = 1120f;
        private const float Height = 650f;
        private static readonly Color Ink = new(0.026f, 0.024f, 0.052f, 0.94f);
        private static readonly Color Panel = new(0.041f, 0.038f, 0.079f, 0.90f);
        private static readonly Color Slot = new(0.087f, 0.068f, 0.145f, 0.91f);
        private static readonly Color Hover = new(0.15f, 0.11f, 0.23f, 0.96f);
        private static readonly Color Rim = new(0.30f, 0.22f, 0.39f, 0.95f);
        private static readonly Color Gold = new(0.85f, 0.69f, 0.47f);
        private static readonly Color Lilac = new(0.75f, 0.64f, 0.94f);
        private static readonly Color Muted = new(0.65f, 0.62f, 0.75f);
        private static readonly Color Text = new(0.95f, 0.91f, 0.98f);

        [SerializeField] private Texture2D backdrop;
        [SerializeField] private Texture2D sigil;
        [SerializeField] private DemonDefinition[] demons = Array.Empty<DemonDefinition>();

        private DemoExpedition expedition;
        private WeaponDefinition selectedWeapon;
        private DemonDefinition selectedDemon;
        private DemonDefinition.Upgrade selectedUpgrade;
        private Vector2 weaponScroll, shopScroll, demonScroll;
        private GUIStyle label;
        private Tab tab;
        private bool open, weaponPage;
        private float timeBeforePause;
        private int closedFrame = -1;
        private MerchantStall merchant;
        private MerchantShopWindow merchantWindow;
        internal bool BlocksGameplay => open || Time.frameCount == closedFrame;
        internal bool MerchantOpen => open && merchant;
        private static Rect OpenButton => new(Screen.width - 188, 12, 176, 34);

        private void Awake() => expedition = GetComponent<DemoExpedition>();

        private void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (!open && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 pointer = mouse.position.ReadValue();
                if (OpenButton.Contains(new Vector2(pointer.x, Screen.height - pointer.y)))
                {
                    Open();
                    return;
                }
            }

            if (keys == null) return;
            if (MerchantOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame || keys.eKey.wasPressedThisFrame || keys.iKey.wasPressedThisFrame)
                    Close();
                else if (keys.tabKey.wasPressedThisFrame)
                    merchantWindow.TogglePage();
                return;
            }
            if (keys.iKey.wasPressedThisFrame)
            {
                if (open) Close();
                else Open();
            }
            else if (open && keys.escapeKey.wasPressedThisFrame)
            {
                if (tab == Tab.Demons && selectedDemon) selectedDemon = null;
                else if (tab == Tab.Inventory && weaponPage) weaponPage = false;
                else if (tab == Tab.Shop) tab = Tab.Inventory;
                else Close();
            }
        }

        private void Open()
        {
            if (!expedition.Equipped) return;
            GetComponent<ArenaFighter>().EndHitstop();
            open = true;
            timeBeforePause = Time.timeScale;
            Time.timeScale = 0f;
            selectedWeapon = expedition.Equipped;
            weaponPage = false;
            tab = Tab.Inventory;
            merchant = null;
        }

        internal void OpenMerchant(MerchantStall stall)
        {
            if (!expedition.Equipped || open || !stall) return;
            Open();
            if (!open) return;
            merchant = stall;
            if (merchantWindow == null || merchantWindow.Owner != stall) merchantWindow = new MerchantShopWindow(stall);
            merchantWindow.Opened(expedition);
        }

        private void Close()
        {
            if (!open) return;
            open = false;
            closedFrame = Time.frameCount;
            Time.timeScale = timeBeforePause;
            if (merchant)
            {
                merchant.OnShopClosed();
                merchant = null;
            }
        }

        private void OnDisable() => Close();

        private void OnGUI()
        {
            if (!open)
            {
                if (expedition.Equipped && GUI.Button(OpenButton, "Инвентарь  [I]")) Open();
                return;
            }

            label ??= new GUIStyle(GUI.skin.label)
            {
                padding = new RectOffset(),
                margin = new RectOffset(),
                richText = false
            };

            if (merchant)
            {
                merchantWindow.Draw(expedition, Close);
                return;
            }

            GUI.depth = -50;
            Paint(new Rect(0, 0, Screen.width, Screen.height), new Color(0.012f, 0.009f, 0.025f, 0.88f));
            var previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / (Width + 32), Screen.height / (Height + 32));
            GUI.matrix = Matrix4x4.TRS(
                new Vector3((Screen.width - Width * scale) / 2, (Screen.height - Height * scale) / 2),
                Quaternion.identity, new Vector3(scale, scale, 1));
            try
            {
                DrawHeader();
                switch (tab)
                {
                    case Tab.Inventory:
                        if (weaponPage && selectedWeapon) DrawWeaponPage();
                        else DrawWeapons();
                        break;
                    case Tab.Shop:
                        DrawShop();
                        break;
                    case Tab.Demons:
                        if (selectedDemon) DrawTree();
                        else DrawDemons();
                        break;
                }
                DrawFooter();
            }
            finally
            {
                GUI.matrix = previous;
            }
        }

        private void DrawHeader()
        {
            var frame = new Rect(0, 0, Width, Height);
            Paint(frame, Ink);
            DrawTexture(frame, backdrop, new Color(0.88f, 0.87f, 1f), ScaleMode.ScaleAndCrop);
            Outline(frame, Rim);
            Outline(new Rect(5, 5, Width - 10, Height - 10), new Color(0.54f, 0.38f, 0.32f, 0.48f));
            Paint(new Rect(6, 6, Width - 12, 118), Ink);
            DrawTexture(new Rect(25, 16, 48, 48), sigil, Gold);
            Label(new Rect(82, 16, 500, 48), "THE CURSED TRAVELLER", 24, Text, bold: true);
            if (Button(new Rect(974, 23, 112, 33), "Закрыть  [I]", Muted)) Close();
            if (Button(new Rect(34, 75, 181, 38), "Инвентарь", Gold, tab == Tab.Inventory))
            {
                tab = Tab.Inventory;
                weaponPage = false;
            }
            if (Button(new Rect(227, 75, 181, 38), "Оружейная", Gold, tab == Tab.Shop))
            {
                tab = Tab.Shop;
                weaponPage = false;
            }
            if (Button(new Rect(420, 75, 222, 38), "Демоническая сторона", Lilac, tab == Tab.Demons))
                tab = Tab.Demons;
            Paint(new Rect(7, 124, Width - 14, 1), Rim);
        }

        private void DrawFooter()
        {
            Paint(new Rect(7, 600, Width - 14, 44), Ink);
            Paint(new Rect(7, 599, Width - 14, 1), Rim);
            bool canGoBack = tab == Tab.Shop || (tab == Tab.Demons && selectedDemon) ||
                (tab == Tab.Inventory && weaponPage);
            string hint = canGoBack ? "Esc  Назад      I  Закрыть" : "Esc / I  Вернуться в игру";
            Label(new Rect(34, 603, 600, 36), hint, 15, Muted);
            Label(new Rect(746, 603, 340, 36), "Игра на паузе", 15, Muted, TextAnchor.MiddleRight);
        }

        private void DrawShop()
        {
            var stock = expedition.ShopStock;
            bool canBuy = expedition.CanUseWeaponServices;
            Label(new Rect(34, 143, 570, 34), "Оружие на продажу", 23, Text, bold: true);
            DrawSilverBalance();
            if (!canBuy)
                Label(new Rect(34, 183, 900, 29), "Покупка оружия доступна в хабе.", 16, Muted);

            var view = new Rect(34, 220, 1052, 350);
            if (stock.Count == 0)
            {
                Label(view, "В продаже пока нет оружия.", 19, Muted, TextAnchor.MiddleCenter);
                return;
            }

            shopScroll = GUI.BeginScrollView(view, shopScroll,
                new Rect(0, 0, 1034, stock.Count * 114 - 10), false, false);
            int row = 0;
            foreach (var weapon in stock)
            {
                if (!weapon) continue;
                float y = row++ * 114;
                Box(new Rect(0, y, 1034, 104), Panel, Rim);
                DrawTexture(new Rect(15, y + 9, 100, 86), weapon.inventoryIcon ? weapon.inventoryIcon : sigil, Color.white);
                Label(new Rect(134, y + 10, 620, 32), weapon.displayName, 22, Text, bold: true);
                Label(new Rect(134, y + 47, 620, 46), weapon.description, 16, Muted, TextAnchor.UpperLeft, wrap: true);

                var action = new Rect(780, y + 49, 232, 36);
                if (expedition.OwnsWeapon(weapon))
                {
                    Label(new Rect(780, y + 12, 232, 28), "В инвентаре", 16, Gold, TextAnchor.MiddleCenter);
                    if (Button(action, "Страница оружия", Gold)) OpenWeaponPage(weapon);
                    continue;
                }

                var price = weapon.price;
                string priceText = price.amount == 0 ? "Бесплатно"
                    : price.resource ? $"{price.resource.displayName} · {price.amount:N0}" : "Цена недоступна";
                Label(new Rect(780, y + 12, 232, 28), priceText, 17, Gold, TextAnchor.MiddleCenter);
                bool affordable = expedition.CanAfford(price);
                if (Button(action, canBuy && !affordable ? "Не хватает средств" : "Купить оружие", Gold,
                    enabled: canBuy && affordable))
                    expedition.TryBuyWeapon(weapon);
            }
            GUI.EndScrollView();
        }

        private void DrawSilverBalance() =>
            Label(new Rect(820, 143, 266, 34), $"Серебро  {expedition.SilverBalance:N0}", 17, Gold,
                TextAnchor.MiddleRight, bold: true);

        private void OpenWeaponPage(WeaponDefinition weapon)
        {
            tab = Tab.Inventory;
            selectedWeapon = weapon;
            weaponPage = true;
        }

        private void DrawWeapons()
        {
            var weapons = expedition.OwnedWeapons;
            Label(new Rect(34, 143, 450, 32), "Человеческое оружие", 23, Text, bold: true);
            Label(new Rect(498, 143, 180, 32), $"В инвентаре  {weapons.Count}", 15, Muted, TextAnchor.MiddleRight);
            var view = new Rect(32, 188, 650, 382);
            int slots = Mathf.Max(8, weapons.Count);
            int rows = Mathf.CeilToInt(slots / 4f);
            weaponScroll = GUI.BeginScrollView(view, weaponScroll,
                new Rect(0, 0, 632, rows * 169 - 12), false, false);
            for (int i = 0; i < slots; i++)
            {
                var cell = new Rect((i % 4) * 159 + 2, (i / 4) * 169, 147, 154);
                if (i >= weapons.Count)
                {
                    Box(cell, new Color(0.033f, 0.029f, 0.066f, 0.63f), new Color(0.24f, 0.18f, 0.32f, 0.65f));
                    DrawTexture(Inside(cell, 49), sigil, new Color(0.56f, 0.46f, 0.69f, 0.21f));
                    continue;
                }

                WeaponDefinition weapon = weapons[i];
                bool equipped = weapon == expedition.Equipped;
                if (Button(cell, "", Gold, weapon == selectedWeapon)) OpenWeaponPage(weapon);
                DrawTexture(new Rect(cell.x + 26, cell.y + 7, 95, 98), weapon.inventoryIcon ? weapon.inventoryIcon : sigil, Color.white);
                Label(new Rect(cell.x + 7, cell.y + 98, 133, 31), weapon.displayName, 15, Text,
                    TextAnchor.MiddleCenter, bold: true, wrap: true);
                if (equipped)
                    Label(new Rect(cell.x + 5, cell.y + 130, 137, 17), "Экипировано", 12, Gold, TextAnchor.MiddleCenter);
            }
            GUI.EndScrollView();

            var details = new Rect(716, 143, 370, 428);
            Box(details, Panel, Rim);
            if (!selectedWeapon) return;

            var art = new Rect(724, 150, 354, 150);
            if (backdrop) DrawTexture(art, backdrop, new Color(0.63f, 0.56f, 0.84f), ScaleMode.ScaleAndCrop);
            DrawTexture(new Rect(825, 155, 152, 140), selectedWeapon.inventoryIcon ? selectedWeapon.inventoryIcon : sigil, Color.white);
            Paint(new Rect(732, 300, 338, 1), Rim);
            Label(new Rect(738, 308, 326, 38), selectedWeapon.displayName, 23, Text, bold: true);
            Label(new Rect(738, 350, 326, 58), selectedWeapon.description, 16, Muted, TextAnchor.UpperLeft, wrap: true);
            WeaponProgression progress = expedition.ProgressFor(selectedWeapon);
            Metric(738, "Урон", $"{progress.Damage(selectedWeapon):0.#}");
            float reach = selectedWeapon.edgeStart == selectedWeapon.edgeEnd
                ? selectedWeapon.reach
                : Mathf.Max(selectedWeapon.edgeStart.x, selectedWeapon.edgeEnd.x);
            Metric(851, "Дальность", $"{reach:0.##}");
            Metric(964, "Первый удар", $"{selectedWeapon.FirstStrikeDuration / progress.AttackSpeed(selectedWeapon):0.##} с");
            bool active = selectedWeapon == expedition.Equipped;
            if (Button(new Rect(738, 512, 154, 38), active ? "Экипировано" : "Экипировать", Gold, active, !active))
                expedition.TryEquip(selectedWeapon);
            if (Button(new Rect(902, 512, 162, 38), "Улучшения", Gold)) weaponPage = true;
        }

        private void DrawWeaponPage()
        {
            WeaponDefinition weapon = selectedWeapon;
            WeaponProgression progress = expedition.ProgressFor(weapon);
            if (Button(new Rect(34, 143, 166, 34), "‹  К инвентарю", Gold)) weaponPage = false;
            Label(new Rect(218, 143, 590, 34), weapon.displayName, 25, Text, bold: true);
            DrawSilverBalance();

            Box(new Rect(34, 194, 326, 376), Panel, Rim);
            DrawTexture(new Rect(90, 208, 214, 200), weapon.inventoryIcon ? weapon.inventoryIcon : sigil, Color.white);
            Label(new Rect(55, 418, 284, 78), weapon.description, 16, Muted, TextAnchor.UpperLeft, wrap: true);
            bool active = weapon == expedition.Equipped;
            if (Button(new Rect(55, 512, 284, 38), active ? "Экипировано" : "Экипировать", Gold, active, !active))
                expedition.TryEquip(weapon);

            bool canBuy = expedition.CanUseWeaponServices;
            Label(new Rect(378, 188, 708, 34), canBuy ? "Прокачка оружия" : "Улучшения можно купить в хабе",
                18, canBuy ? Gold : Muted, bold: true);
            DrawWeaponUpgrade(0, WeaponUpgrade.Damage, "Урон",
                $"Базовый урон  {progress.Damage(weapon):0.#}", canBuy);
            DrawWeaponUpgrade(1, WeaponUpgrade.AttackSpeed, "Скорость атаки",
                $"Скорость атак  ×{progress.AttackSpeed(weapon):0.##}", canBuy);
            DrawWeaponUpgrade(2, WeaponUpgrade.CriticalChance, "Критический удар",
                $"Шанс  {progress.CriticalChance(weapon):0%}    ·    Урон  ×{WeaponProgression.CriticalMultiplier:0.##}", canBuy);
            if (weapon.Ability == WeaponAbility.DashStrike)
                DrawWeaponUpgrade(3, WeaponUpgrade.Ability, "Удар в рывке",
                    "Shift / K  ·  Клинок наносит урон целям на пути рывка.", canBuy);
            else if (weapon.Ability == WeaponAbility.Hook)
                DrawWeaponUpgrade(3, WeaponUpgrade.Ability, "Хук",
                    "2  ·  Коса стягивает врагов перед героем и оглушает их.", canBuy);
        }

        private void DrawWeaponUpgrade(int row, WeaponUpgrade upgrade, string title, string detail, bool canBuy)
        {
            var curve = selectedWeapon.UpgradeCurve(upgrade);
            int level = expedition.ProgressFor(selectedWeapon).Level(upgrade);
            bool maxed = level >= curve.maxLevel;
            int price = curve.PriceAt(level);
            bool affordable = expedition.SilverBalance >= price;
            float y = 228 + row * 84;
            Box(new Rect(378, y, 708, 76), Panel, Rim);
            Label(new Rect(396, y + 6, 480, 28), title, 19, Text, bold: true);
            if (upgrade != WeaponUpgrade.Ability)
            {
                Label(new Rect(684, y + 6, 182, 28), $"Уровень {level}/{curve.maxLevel}", 15, Muted,
                    TextAnchor.MiddleRight);
                if (!maxed) detail += upgrade == WeaponUpgrade.CriticalChance
                    ? $"    ·    +{curve.bonusPerLevel * 100f:0.#} п. п."
                    : $"    ·    +{curve.bonusPerLevel:0%} за уровень";
            }
            Label(new Rect(396, y + 39, 470, 26), detail, 15, Muted);
            string action = maxed
                ? upgrade == WeaponUpgrade.Ability ? "Открыто" : "Макс. уровень"
                : !canBuy ? $"{price:N0} сер." : affordable ? $"Купить · {price:N0} сер." : $"Нужно {price:N0} сер.";
            if (Button(new Rect(880, y + 19, 186, 36), action, Gold, maxed, canBuy && affordable && !maxed))
                expedition.TryUpgradeWeapon(selectedWeapon, upgrade);
        }

        private void Metric(int x, string name, string value)
        {
            Paint(new Rect(x, 424, 99, 1), Rim);
            Label(new Rect(x, 429, 104, 22), name, 13, Muted);
            Label(new Rect(x, 452, 104, 28), value, 20, Text, bold: true);
        }

        private void DrawDemons()
        {
            Label(new Rect(34, 143, 400, 32), "Демоны", 23, Text, bold: true);
            var area = new Rect(34, 187, 1052, 384);
            Box(area, new Color(0.032f, 0.024f, 0.067f, 0.68f), Rim);
            int count = 0;
            foreach (var demon in demons)
                if (demon) count++;

            if (count == 0)
            {
                DrawTexture(new Rect(448, 215, 224, 224), sigil, new Color(0.87f, 0.76f, 1f, 0.92f));
                Label(new Rect(54, 435, 1012, 37), "Демонов пока нет", 27, Text, TextAnchor.MiddleCenter, bold: true);
                Label(new Rect(54, 475, 1012, 30), "Открытые демоны и их деревья прокачки появятся здесь.", 17, Muted, TextAnchor.MiddleCenter);
                return;
            }

            var view = new Rect(48, 201, 1024, 356);
            demonScroll = GUI.BeginScrollView(view, demonScroll,
                new Rect(0, 0, 1008, Mathf.CeilToInt(count / 4f) * 162 - 12), false, false);
            int index = 0;
            foreach (var demon in demons)
            {
                if (!demon) continue;
                var cell = new Rect(index % 4 * 250 + 2, index / 4 * 162, 234, 150);
                if (Button(cell, "", Lilac))
                {
                    selectedDemon = demon;
                    selectedUpgrade = null;
                }
                DrawTexture(new Rect(cell.x + 72, cell.y + 8, 90, 90), demon.portrait ? demon.portrait : sigil, Color.white);
                Label(new Rect(cell.x + 9, cell.y + 103, 216, 39), demon.displayName, 19, Text, TextAnchor.MiddleCenter, bold: true, wrap: true);
                index++;
            }
            GUI.EndScrollView();
        }

        private void DrawTree()
        {
            DemonDefinition demon = selectedDemon;
            if (Button(new Rect(34, 143, 118, 32), "‹  К демонам", Lilac)) selectedDemon = null;
            Label(new Rect(168, 143, 530, 32), demon.displayName, 23, Text, bold: true);
            Label(new Rect(716, 143, 370, 32), "Дерево прокачки", 19, Lilac, bold: true);
            var field = new Rect(34, 187, 652, 384);
            Box(field, new Color(0.032f, 0.023f, 0.073f, 0.60f), Rim);
            foreach (var node in demon.upgrades)
            {
                if (node == null || demon.FindUpgrade(node.id) != node) continue;
                foreach (string id in node.prerequisites)
                {
                    var parent = demon.FindUpgrade(id);
                    if (parent == null || parent == node) continue;
                    Vector2 start = NodePosition(field, parent);
                    Vector2 end = NodePosition(field, node);
                    Color color = expedition.Demons.IsUnlocked(demon, parent.id) ? Lilac : Rim;
                    DrawLine(start, end, color);
                }
            }

            int count = 0;
            foreach (var node in demon.upgrades)
            {
                if (node == null || demon.FindUpgrade(node.id) != node) continue;
                count++;
                Vector2 center = NodePosition(field, node);
                var rect = new Rect(center.x - 25, center.y - 25, 50, 50);
                bool unlocked = expedition.Demons.IsUnlocked(demon, node.id);
                bool ready = expedition.Demons.MeetsPrerequisites(demon, node);
                Color color = unlocked ? Gold : ready ? Lilac : Muted;
                if (Button(rect, "", color, node == selectedUpgrade)) selectedUpgrade = node;
                DrawTexture(Inside(rect, 5), node.icon ? node.icon : sigil, color);
                Label(new Rect(center.x - 70, center.y + 29, 140, 25), node.displayName, 13, color, TextAnchor.MiddleCenter);
            }
            if (count == 0)
                Label(field, "У этого демона пока нет улучшений", 20, Muted, TextAnchor.MiddleCenter);

            Box(new Rect(716, 187, 370, 384), Panel, Rim);
            DrawUpgradeDetails(demon);
        }

        private void DrawUpgradeDetails(DemonDefinition demon)
        {
            var node = selectedUpgrade;
            if (node == null)
            {
                DrawTexture(new Rect(841, 211, 120, 120), demon.portrait ? demon.portrait : sigil, Lilac);
                Label(new Rect(738, 344, 326, 122), demon.description, 17, Text, TextAnchor.UpperLeft, wrap: true);
                Label(new Rect(738, 513, 326, 37), "Выбери узел на дереве", 16, Muted);
                return;
            }

            DrawTexture(new Rect(856, 203, 90, 90), node.icon ? node.icon : sigil, Lilac);
            Label(new Rect(738, 303, 326, 46), node.displayName, 22, Text, bold: true, wrap: true);
            Label(new Rect(738, 351, 326, 96), node.description, 16, Muted, TextAnchor.UpperLeft, wrap: true);
            bool unlocked = expedition.Demons.IsUnlocked(demon, node.id);
            bool ready = expedition.Demons.MeetsPrerequisites(demon, node);
            bool affordable = expedition.CanAfford(node.cost);
            string cost = node.cost.amount == 0 ? "Бесплатно" : node.cost.resource
                ? $"{node.cost.resource.displayName}  {expedition.Total(node.cost.resource)} / {node.cost.amount}"
                : "Стоимость не задана";
            Label(new Rect(738, 460, 326, 34), cost, 17, Lilac);
            string action = unlocked ? "Открыто" : !ready ? "Нужны предыдущие узлы" :
                !affordable ? "Не хватает ресурса" : "Открыть улучшение";
            if (Button(new Rect(738, 512, 326, 38), action, Lilac, unlocked, !unlocked && ready && affordable))
                expedition.Demons.TryUnlock(expedition, demon, node);
        }

        private static Vector2 NodePosition(Rect field, DemonDefinition.Upgrade node) => new(
            Mathf.Lerp(field.xMin + 72, field.xMax - 72, node.position.x),
            Mathf.Lerp(field.yMin + 35, field.yMax - 64, node.position.y));

        private bool Button(Rect rect, string title, Color accent, bool selected = false, bool enabled = true)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            Box(rect, selected || hover ? Hover : Slot, selected || hover ? accent : Rim);
            if (selected) Paint(new Rect(rect.x + 1, rect.y + 1, 3, rect.height - 2), accent);
            bool previous = GUI.enabled;
            GUI.enabled = previous && enabled;
            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            GUI.enabled = previous;
            if (title.Length > 0) Label(rect, title, 16, selected ? accent : enabled ? Text : Muted, TextAnchor.MiddleCenter, bold: true);
            return clicked;
        }

        private void Label(Rect rect, string value, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, bool bold = false, bool wrap = false)
        {
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = align;
            label.normal.textColor = color;
            label.wordWrap = wrap;
            label.clipping = TextClipping.Clip;
            GUI.Label(rect, value ?? "", label);
        }

        private static void DrawLine(Vector2 start, Vector2 end, Color color)
        {
            Vector2 delta = end - start;
            if (delta.sqrMagnitude < 1f) return;
            Matrix4x4 matrix = GUI.matrix;
            var rotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            GUI.matrix = matrix * Matrix4x4.TRS(start, rotation, Vector3.one);
            Paint(new Rect(0, -1, delta.magnitude, 2), color);
            GUI.matrix = matrix;
        }

        private static Rect Inside(Rect rect, float padding) => new(
            rect.x + padding, rect.y + padding, rect.width - padding * 2, rect.height - padding * 2);

        private static void Box(Rect rect, Color fill, Color border)
        {
            Paint(rect, fill);
            Outline(rect, border);
        }

        private static void Outline(Rect r, Color color)
        {
            Paint(new Rect(r.x, r.y, r.width, 1), color);
            Paint(new Rect(r.x, r.yMax - 1, r.width, 1), color);
            Paint(new Rect(r.x, r.y, 1, r.height), color);
            Paint(new Rect(r.xMax - 1, r.y, 1, r.height), color);
        }

        private static void Paint(Rect rect, Color color) => DrawTexture(rect, Texture2D.whiteTexture, color, ScaleMode.StretchToFill);

        private static void DrawTexture(Rect rect, Texture2D texture, Color tint, ScaleMode mode = ScaleMode.ScaleToFit)
        {
            if (!texture || Event.current.type != EventType.Repaint) return;
            Color previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, texture, mode, true);
            GUI.color = previous;
        }
    }
}
