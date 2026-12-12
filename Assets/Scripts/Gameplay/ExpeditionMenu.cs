using System;
using System.Collections.Generic;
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
        // brush ink on paper (was night-violet); names kept so the layout code reads the same
        private static readonly Color Ink = new(0.10f, 0.075f, 0.085f, 0.94f);
        private static readonly Color Panel = new(0.80f, 0.76f, 0.72f, 0.55f);
        private static readonly Color Slot = new(0.80f, 0.76f, 0.72f, 0.45f);
        private static readonly Color Hover = new(0.70f, 0.60f, 0.58f, 0.75f);
        private static readonly Color Rim = new(0.16f, 0.12f, 0.13f, 0.75f);
        private static readonly Color Gold = new(0.50f, 0.07f, 0.10f);
        private static readonly Color Lilac = new(0.36f, 0.09f, 0.20f);
        private static readonly Color Muted = new(0.38f, 0.32f, 0.33f);
        private static readonly Color Text = new(0.10f, 0.075f, 0.085f);
        private InkUiSkin skin;
        private bool Inked => skin && skin.Ready;

        [SerializeField] private Texture2D backdrop;
        [SerializeField] private Texture2D sigil;
        [SerializeField] private DemonDefinition[] demons = Array.Empty<DemonDefinition>();

        private DemoExpedition expedition;
        private WeaponDefinition selectedWeapon;
        private WeaponUpgrade selectedBranch;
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
        private readonly CurseMenuEffects curseEffects = new();
        private readonly List<DemonDefinition> acquiredCurses = new();

        internal Texture2D CurseSigil => sigil;
        internal CurseMenuEffects CurseEffects => curseEffects;
        internal bool BlocksGameplay => open || Time.frameCount == closedFrame;
        internal bool MerchantOpen => open && merchant;
        private static Rect OpenButton => new(Screen.width - 188, 12, 176, 34);

        internal DemonDefinition FindDemon(string assetName) =>
            Array.Find(demons, demon => demon && demon.name == assetName);

        internal void CollectAcquiredCurses(List<DemonDefinition> result)
        {
            result.Clear();
            var belfryCurse = expedition.UnlockedBelfryCurse;
            foreach (var demon in demons)
                if (demon && demon != belfryCurse && !result.Contains(demon)) result.Add(demon);
            if (belfryCurse) result.Add(belfryCurse);
        }

        private void Awake() => expedition = GetComponent<DemoExpedition>();

        private void Update()
        {
            if (expedition.PauseBlocksGameplay) return;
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
                if (keys.fKey.wasPressedThisFrame || keys.iKey.wasPressedThisFrame)
                    Close();
                else if (keys.escapeKey.wasPressedThisFrame)
                {
                    if (!merchantWindow.BackFromCurseTree()) Close();
                }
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
                if (tab == Tab.Demons && selectedDemon) ClearCurseSelection();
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
            if (merchantWindow == null || merchantWindow.Owner != stall) merchantWindow = new MerchantShopWindow(stall, this);
            merchantWindow.Opened(expedition);
        }

        private void Close()
        {
            if (!open) return;
            open = false;
            closedFrame = Time.frameCount;
            Time.timeScale = timeBeforePause;
            curseEffects.Release();
            if (merchant)
            {
                merchant.OnShopClosed();
                merchant = null;
            }
        }

        private void OnDisable() => Close();

        private void OnGUI()
        {
            if (expedition.PauseBlocksGameplay) return;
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
            skin ??= InkUiSkin.Get();

            if (merchant)
            {
                merchantWindow.Draw(expedition, Close);
                return;
            }

            GUI.depth = -50;
            if (Inked) skin.DrawBackdrop(new Rect(0, 0, Screen.width, Screen.height), false);
            else Paint(new Rect(0, 0, Screen.width, Screen.height), new Color(0.012f, 0.009f, 0.025f, 0.88f));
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
                        if (selectedDemon && (selectedDemon == expedition.UnlockedBelfryCurse ||
                            Array.IndexOf(demons, selectedDemon) >= 0)) DrawTree();
                        else
                        {
                            if (selectedDemon || selectedUpgrade != null) ClearCurseSelection();
                            DrawDemons();
                        }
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
            if (Inked) skin.DrawPanel(frame, 1f, 34f);
            else
            {
                Paint(frame, Ink);
                DrawTexture(frame, backdrop, new Color(0.88f, 0.87f, 1f), ScaleMode.ScaleAndCrop);
                Outline(frame, Rim);
                Paint(new Rect(6, 6, Width - 12, 118), Ink);
            }
            DrawTexture(new Rect(25, 16, 48, 48), sigil, Gold);
            Label(new Rect(82, 16, 500, 48), "Проклятый странник", 28, Gold, bold: true);
            if (Button(Inked ? new Rect(926, 30, 130, 34) : new Rect(950, 23, 120, 33), "Закрыть  [I]", Muted)) Close();
            if (Button(new Rect(34, 75, 181, 38), "Инвентарь", Gold, tab == Tab.Inventory))
            {
                if (tab == Tab.Demons) ClearCurseSelection();
                tab = Tab.Inventory;
                weaponPage = false;
            }
            if (Button(new Rect(227, 75, 181, 38), "Оружейная", Gold, tab == Tab.Shop))
            {
                if (tab == Tab.Demons) ClearCurseSelection();
                tab = Tab.Shop;
                weaponPage = false;
            }
            if (Button(new Rect(420, 75, 222, 38), expedition.CurseText("tab"), Lilac, tab == Tab.Demons))
            {
                tab = Tab.Demons;
                ClearCurseSelection();
            }
            if (Inked) skin.DrawUnderline(new Rect(20, 120, Width - 40, 12), new Color(1f, 1f, 1f, 0.8f));
            else Paint(new Rect(7, 124, Width - 14, 1), Rim);
        }

        private void DrawFooter()
        {
            if (!Inked)
            {
                Paint(new Rect(7, 600, Width - 14, 44), Ink);
                Paint(new Rect(7, 599, Width - 14, 1), Rim);
            }
            bool canGoBack = tab == Tab.Shop || (tab == Tab.Demons && selectedDemon) ||
                (tab == Tab.Inventory && weaponPage);
            string hint = canGoBack ? "Esc  Назад      I  Закрыть" : "Esc / I  Вернуться в игру";
            float fy = Inked ? 572f : 603f;
            Label(new Rect(Inked ? 44 : 34, fy, 600, 36), hint, 15, Inked ? Text : Muted);
            Label(new Rect(Inked ? 730 : 746, fy, 340, 36), "Игра на паузе", 15, Inked ? Text : Muted, TextAnchor.MiddleRight);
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
                DrawTexture(new Rect(15, y + 9, 100, 86), Icon(weapon), Color.white);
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
            selectedBranch = WeaponUpgrade.Damage;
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
                DrawTexture(new Rect(cell.x + 34, cell.y + 12, 79, 80), Icon(weapon), Color.white);
                Label(new Rect(cell.x + 12, cell.y + 92, 123, 34), weapon.displayName, 15, Text,
                    TextAnchor.MiddleCenter, bold: true, wrap: true);
                if (equipped)
                    Label(new Rect(cell.x + 5, cell.y + 125, 137, 17), "Экипировано", 12, Gold, TextAnchor.MiddleCenter);
            }
            GUI.EndScrollView();

            var details = new Rect(716, 143, 370, 428);
            Box(details, Panel, Rim);
            if (!selectedWeapon) return;

            var art = new Rect(724, 150, 354, 150);
            if (Inked) skin.DrawCard(art, new Color(0.82f, 0.76f, 0.73f, 0.9f));
            else if (backdrop) DrawTexture(art, backdrop, new Color(0.63f, 0.56f, 0.84f), ScaleMode.ScaleAndCrop);
            DrawTexture(new Rect(825, 155, 152, 140), Icon(selectedWeapon), Color.white);
            Paint(new Rect(732, 300, 338, 1), Rim);
            Label(new Rect(738, 308, 326, 38), selectedWeapon.displayName, 23, Text, bold: true);
            Label(new Rect(738, 350, 326, 58), selectedWeapon.description, 16, Muted, TextAnchor.UpperLeft, wrap: true);
            WeaponProgression progress = expedition.ProgressFor(selectedWeapon);
            Metric(738, "Урон", $"{progress.Damage(selectedWeapon):0.#}");
            float reach = selectedWeapon.edgeStart == selectedWeapon.edgeEnd
                ? selectedWeapon.reach
                : Mathf.Max(selectedWeapon.edgeStart.x, selectedWeapon.edgeEnd.x);
            Metric(851, "Дальность", $"{reach:0.##}");
            Metric(964, "Первый удар", $"{selectedWeapon.FirstStrikeDuration:0.##} с");
            bool active = selectedWeapon == expedition.Equipped;
            if (Button(new Rect(738, 512, 154, 38), active ? "Экипировано" : "Экипировать", Gold, active, !active))
                expedition.TryEquip(selectedWeapon);
            if (Button(new Rect(902, 512, 162, 38), "Улучшения", Gold)) OpenWeaponPage(selectedWeapon);
        }

        private void DrawWeaponPage()
        {
            WeaponDefinition weapon = selectedWeapon;
            WeaponProgression progress = expedition.ProgressFor(weapon);
            if (Button(new Rect(34, 143, 166, 34), "‹  К инвентарю", Gold)) weaponPage = false;
            Label(new Rect(218, 143, 590, 34), weapon.displayName, 25, Text, bold: true);
            DrawSilverBalance();

            Box(new Rect(34, 188, 622, 269), Panel, Rim);
            var center = new Vector2(345, 323);
            for (int i = 0; i <= (int)WeaponUpgrade.Unique; i++)
            {
                float angle = (i * 72f - 90f) * Mathf.Deg2Rad;
                var node = center + new Vector2(183f * Mathf.Cos(angle), 102f * Mathf.Sin(angle));
                var branch = (WeaponUpgrade)i;
                bool locked = !progress.MeetsPrerequisites(branch) || weapon.UpgradeCurve(branch).maxLevel == 0;
                DrawLine(center, node, branch == selectedBranch ? Gold : Rim);
                var rect = new Rect(node.x - 74, node.y - 23, 148, 46);
                if (Button(rect, "", locked ? Muted : Gold, branch == selectedBranch)) selectedBranch = branch;
                Label(new Rect(rect.x, rect.y + 2, rect.width, 22), BranchTitle(weapon, branch), 16,
                    locked ? Muted : Text, TextAnchor.MiddleCenter, bold: true);
                string status = locked ? "Закрыто" : $"{progress.Level(branch)} / {weapon.UpgradeCurve(branch).maxLevel}";
                Label(new Rect(rect.x, rect.y + 23, rect.width, 19), status, 13,
                    branch == selectedBranch && !locked ? Gold : Muted, TextAnchor.MiddleCenter);
            }

            var hub = new Rect(268, 269, 154, 105);
            Box(hub, Ink, Gold);
            DrawTexture(new Rect(315, 274, 60, 53), Icon(weapon), Color.white);
            Label(new Rect(271, 327, 148, 20), weapon.displayName, 13, Text, TextAnchor.MiddleCenter, bold: true);
            Label(new Rect(271, 347, 148, 22), progress.IsTempered ? "Закалка I" : "Без закалки", 13, Gold,
                TextAnchor.MiddleCenter);

            DrawBranchDetails(weapon, progress);
            DrawWeaponMilestones(weapon, progress);
        }

        private static string BranchTitle(WeaponDefinition weapon, WeaponUpgrade branch) => branch switch
        {
            WeaponUpgrade.Damage => "Урон",
            WeaponUpgrade.CriticalChance => "Крит",
            WeaponUpgrade.Execution => "Казнь",
            WeaponUpgrade.Loot => "Добыча",
            WeaponUpgrade.Unique when weapon.Ability == WeaponAbility.DashStrike => "Разгон",
            WeaponUpgrade.Unique when weapon.Ability == WeaponAbility.Hook => "Жатва",
            _ => "Уникальная ветка"
        };

        private static string BranchEffect(WeaponDefinition weapon, WeaponProgression progress, WeaponUpgrade branch, int next) =>
            branch switch
            {
                WeaponUpgrade.Damage => $"{progress.Damage(weapon, next):0.#} урона",
                WeaponUpgrade.CriticalChance => $"{progress.CriticalChance(weapon, next):0%} шанс · ×{progress.CriticalMultiplier(next):0.##}",
                WeaponUpgrade.Execution => $"{progress.ExecutionChance(weapon, next):0%} шанс казни",
                WeaponUpgrade.Loot => $"{progress.DoubleSilverChance(weapon, next):0%} шанс ×2 серебра",
                WeaponUpgrade.Unique when weapon.Ability == WeaponAbility.DashStrike =>
                    $"×{progress.DashDamageMultiplier(weapon, next):0.##} урона рывка",
                WeaponUpgrade.Unique => $"×{progress.HarvestMultiplier(weapon, next):0.##} крови",
                _ => ""
            };

        private void DrawBranchDetails(WeaponDefinition weapon, WeaponProgression progress)
        {
            var branch = selectedBranch;
            int level = progress.Level(branch);
            int max = weapon.UpgradeCurve(branch).maxLevel;
            Box(new Rect(674, 188, 412, 269), Panel, Rim);
            Label(new Rect(694, 202, 250, 32), BranchTitle(weapon, branch), 24, Text, bold: true);
            Label(new Rect(944, 202, 122, 32), $"Уровень {level}/{max}", 14, Gold, TextAnchor.MiddleRight);
            if (max == 0) return;

            string description = branch switch
            {
                WeaponUpgrade.Damage => "+10% базового урона за уровень.",
                WeaponUpgrade.CriticalChance => "+5 п. п. к шансу и +0,1 к множителю за уровень.",
                WeaponUpgrade.Execution => "Шанс добить врага, если до попадания у него меньше 25% здоровья.",
                WeaponUpgrade.Loot => "Шанс удвоить серебро за добивание этим оружием.",
                WeaponUpgrade.Unique when weapon.Ability == WeaponAbility.DashStrike => "+15% урона удара в рывке за уровень.",
                _ => "+0,1 к множителю крови за добивание, до ×2."
            };
            Label(new Rect(694, 240, 372, 52), description, 16, Muted, TextAnchor.UpperLeft, wrap: true);
            Paint(new Rect(694, 299, 372, 1), Rim);
            Label(new Rect(694, 309, 372, 25), $"Сейчас     {BranchEffect(weapon, progress, branch, 0)}", 16, Text);
            if (level < max)
                Label(new Rect(694, 339, 372, 25), $"Далее      {BranchEffect(weapon, progress, branch, 1)}", 16, Gold);

            int price = expedition.UpgradePrice(weapon, branch, out bool discounted);
            if (level < max && discounted)
                Label(new Rect(694, 370, 372, 19), "Половина цены · уровень куплен на другом оружии", 13, Lilac);
            DrawPurchase(new Rect(694, 399, 372, 36), weapon, progress, branch, price, "Макс. уровень", "Нужна закалка I");
        }

        private void DrawWeaponMilestones(WeaponDefinition weapon, WeaponProgression progress)
        {
            const int required = WeaponProgression.RequiredCommonLevels;
            int completed = Mathf.Min(progress.CommonLevels, required);
            Box(new Rect(34, 468, 1052, 55), Panel, Rim);
            Label(new Rect(51, 473, 138, 23), "Закалка I", 17, Text, bold: true);
            Label(new Rect(198, 474, 640, 22), "×1,25 к урону · открывает уникальную ветку", 15, Muted);
            Label(new Rect(51, 496, 147, 18), $"Общие уровни  {completed}/{required}", 13, Gold);
            Paint(new Rect(198, 502, 172, 5), Rim);
            Paint(new Rect(198, 502, 172f * completed / required, 5), Gold);
            int price = expedition.UpgradePrice(weapon, WeaponUpgrade.Tempering, out _);
            DrawPurchase(new Rect(828, 478, 241, 35), weapon, progress, WeaponUpgrade.Tempering,
                price, "Закалено", $"Нужно {required} уровней");

            if (weapon.Ability == WeaponAbility.None) return;
            Box(new Rect(34, 533, 1052, 55), Panel, Rim);
            bool hook = weapon.Ability == WeaponAbility.Hook;
            Label(new Rect(51, 539, 150, 21), "Способность", 14, Muted);
            Label(new Rect(51, 560, 150, 22), hook ? "Хук" : "Удар в рывке", 17, Text, bold: true);
            Label(new Rect(203, 543, 600, 34), hook ? "E · Стягивает и оглушает врагов" :
                "E · Наносит урон на пути рывка", 15, Muted);
            price = expedition.UpgradePrice(weapon, WeaponUpgrade.Ability, out _);
            DrawPurchase(new Rect(828, 543, 241, 35), weapon, progress, WeaponUpgrade.Ability, price, "Открыто", "");
        }

        private void DrawPurchase(Rect rect, WeaponDefinition weapon, WeaponProgression progress,
            WeaponUpgrade upgrade, int price, string maxLabel, string lockedLabel)
        {
            bool maxed = progress.Level(upgrade) >= weapon.UpgradeCurve(upgrade).maxLevel;
            bool ready = progress.MeetsPrerequisites(upgrade);
            bool inHub = expedition.CanUseWeaponServices;
            bool affordable = expedition.SilverBalance >= price;
            string cost = $"{price:N0} сер.";
            string action = maxed ? maxLabel : !ready ? $"{lockedLabel} · {cost}" :
                !inHub ? $"В хабе · {cost}" : !affordable ? $"Нужно {cost}" : $"Купить · {cost}";
            if (Button(rect, action, Gold, maxed, !maxed && ready && inHub && affordable))
                expedition.TryUpgradeWeapon(weapon, upgrade);
        }

        private void Metric(int x, string name, string value)
        {
            Paint(new Rect(x, 424, 99, 1), Rim);
            Label(new Rect(x, 429, 104, 22), name, 13, Muted);
            Label(new Rect(x, 452, 104, 28), value, 20, Text, bold: true);
        }

        private void ClearCurseSelection()
        {
            selectedDemon = null;
            selectedUpgrade = null;
            curseEffects.ResetHover();
        }

        private void DrawDemons()
        {
            Label(new Rect(34, 143, 400, 32), expedition.CurseText("tab"), 23, Text, bold: true);
            var area = new Rect(34, 187, 1052, 384);
            Box(area, new Color(0.032f, 0.024f, 0.067f, 0.68f), Rim);
            CollectAcquiredCurses(acquiredCurses);
            int count = acquiredCurses.Count;

            if (count == 0)
            {
                DrawTexture(new Rect(448, 215, 224, 224), sigil, new Color(0.87f, 0.76f, 1f, 0.92f));
                Label(new Rect(54, 435, 1012, 37), expedition.CurseText("empty"), 27, Text, TextAnchor.MiddleCenter, bold: true);
                Label(new Rect(54, 475, 1012, 30), expedition.CurseText("hint"), 17, Muted, TextAnchor.MiddleCenter);
                return;
            }

            var view = new Rect(48, 201, 1024, 356);
            demonScroll = GUI.BeginScrollView(view, demonScroll,
                new Rect(0, 0, 1008, Mathf.CeilToInt(count / 4f) * 162 - 12), false, false);
            for (int i = 0; i < count; i++) DrawDemonCard(acquiredCurses[i], i);
            GUI.EndScrollView();
        }

        private void DrawDemonCard(DemonDefinition demon, int index)
        {
            var cell = new Rect(index % 4 * 250 + 2, index / 4 * 162, 234, 150);
            if (Button(cell, "", Lilac))
            {
                selectedDemon = demon;
                selectedUpgrade = null;
            }
            DrawTexture(new Rect(cell.x + 72, cell.y + 8, 90, 90), demon.portrait ? demon.portrait : sigil, Color.white);
            Label(new Rect(cell.x + 9, cell.y + 103, 216, 39), demon == expedition.UnlockedBelfryCurse ? expedition.CurseText("name") : demon.displayName, 19, Text, TextAnchor.MiddleCenter, bold: true, wrap: true);
        }

        private void DrawTree()
        {
            DemonDefinition demon = selectedDemon;
            if (Button(new Rect(34, 143, 118, 32), expedition.CurseText("back"), Lilac))
            {
                ClearCurseSelection();
                return;
            }
            Label(new Rect(168, 143, 530, 32), demon == expedition.UnlockedBelfryCurse ? expedition.CurseText("name") : demon.displayName, 23, Text, bold: true);
            Label(new Rect(716, 143, 370, 32), expedition.CurseText("tree"), 19, Lilac, bold: true);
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
                curseEffects.DrawHover(node, new Rect(center.x - 44, center.y - 44, 88, 88), rect);
                if (unlocked && demon == expedition.UnlockedBelfryCurse) CurseMenuEffects.DrawUnlockedOutline(rect);
                DrawTexture(Inside(rect, 5), node.icon ? node.icon : sigil, color);
                Label(new Rect(center.x - 70, center.y + 29, 140, 25), demon == expedition.UnlockedBelfryCurse ? expedition.CurseText(node.id + ".name") : node.displayName, 13, color, TextAnchor.MiddleCenter);
            }
            if (count == 0)
                Label(field, "У этого проклятия пока нет улучшений", 20, Muted, TextAnchor.MiddleCenter);

            Box(new Rect(716, 187, 370, 384), Panel, Rim);
            DrawUpgradeDetails(demon);
        }

        private void DrawUpgradeDetails(DemonDefinition demon)
        {
            var node = selectedUpgrade;
            if (node == null)
            {
                DrawTexture(new Rect(841, 211, 120, 120), demon.portrait ? demon.portrait : sigil, Lilac);
                Label(new Rect(738, 344, 326, 122), demon == expedition.UnlockedBelfryCurse ? expedition.CurseText("desc") : demon.description, 17, Text, TextAnchor.UpperLeft, wrap: true);
                if (demon.upgrades.Length > 0) Label(new Rect(738, 513, 326, 37), expedition.CurseText("select"), 16, Muted);
                return;
            }

            DrawTexture(new Rect(856, 203, 90, 90), node.icon ? node.icon : sigil, Lilac);
            Label(new Rect(738, 303, 326, 46), demon == expedition.UnlockedBelfryCurse ? expedition.CurseText(node.id + ".name") : node.displayName, 22, Text, bold: true, wrap: true);
            Label(new Rect(738, 351, 326, 96), demon == expedition.UnlockedBelfryCurse ? expedition.CurseText(node.id + ".desc") : node.description, 16, Muted, TextAnchor.UpperLeft, wrap: true);
            bool unlocked = expedition.Demons.IsUnlocked(demon, node.id);
            bool ready = expedition.Demons.MeetsPrerequisites(demon, node);
            bool affordable = expedition.CanAfford(node.cost);
            string cost = node.cost.amount == 0 ? expedition.CurseText("free") : node.cost.resource
                ? $"{(demon == expedition.UnlockedBelfryCurse ? expedition.CurseText("blood") : node.cost.resource.displayName)}  {expedition.Total(node.cost.resource)} / {node.cost.amount}"
                : "Стоимость не задана";
            Label(new Rect(738, 460, 326, 34), cost, 17, Lilac);
            string action = unlocked ? expedition.CurseText("owned") : !ready ? expedition.CurseText("need") :
                !affordable ? expedition.CurseText("poor") : expedition.CurseText("buy");
            if (Button(new Rect(738, 512, 326, 38), action, Lilac, unlocked, !unlocked && ready && affordable))
                expedition.Demons.TryUnlock(expedition, demon, node);
        }

        private static Vector2 NodePosition(Rect field, DemonDefinition.Upgrade node) => new(
            Mathf.Lerp(field.xMin + 72, field.xMax - 72, node.position.x),
            Mathf.Lerp(field.yMin + 35, field.yMax - 64, node.position.y));

        private bool Button(Rect rect, string title, Color accent, bool selected = false, bool enabled = true)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            if (Inked && title.Length > 0)
            {
                // a brush stroke: black at rest, blood when hovered or chosen, washed out when unavailable
                var stroke = !enabled && !selected ? skin.buttonOff : selected || hover ? skin.buttonHover : skin.button;
                var r = new Rect(rect.x - 6f, rect.y - 4f, rect.width + 12f, rect.height + 8f);
                DrawTexture(r, stroke, Color.white, ScaleMode.StretchToFill);
                bool was = GUI.enabled;
                GUI.enabled = was && enabled;
                bool hit = GUI.Button(rect, GUIContent.none, GUIStyle.none);
                GUI.enabled = was;
                Label(rect, title, 17, enabled || selected ? InkUiSkin.Paper : new Color(0.25f, 0.2f, 0.21f),
                    TextAnchor.MiddleCenter, bold: true);
                return hit;
            }
            if (Inked)
            {
                // a paper card; chosen or hovered cards get a red brush mark underneath
                skin.DrawCard(rect, selected ? new Color(1f, 0.88f, 0.86f, 0.98f) : hover ? new Color(0.95f, 0.9f, 0.88f, 0.95f) : new Color(1f, 1f, 1f, 0.82f));
                if (selected || hover)
                    skin.DrawUnderline(new Rect(rect.x + 10f, rect.yMax - 12f, rect.width - 20f, 10f),
                        selected ? InkUiSkin.BloodBright : new Color(0.3f, 0.2f, 0.2f, 0.7f));
            }
            else
            {
                Box(rect, selected || hover ? Hover : Slot, selected || hover ? accent : Rim);
                if (selected) Paint(new Rect(rect.x + 1, rect.y + 1, 3, rect.height - 2), accent);
            }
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
            if (Inked)
            {
                label.font = bold ? skin.serifBold : skin.serif;
                label.fontStyle = FontStyle.Normal;
            }
            else label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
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

        private void Box(Rect rect, Color fill, Color border)
        {
            if (Inked)
            {
                skin.DrawCard(rect, new Color(1f, 1f, 1f, 0.8f));
                return;
            }
            Paint(rect, fill);
            Outline(rect, border);
        }

        private Texture2D Icon(WeaponDefinition weapon)
        {
            if (!weapon) return sigil;
            if (!merchantLook)
            {
                var stall = FindFirstObjectByType<MerchantStall>();
                merchantLook = stall ? stall : null;
            }
            var ink = merchantLook ? merchantLook.Style.IconFor(weapon) : null;
            return ink ? ink : weapon.inventoryIcon ? weapon.inventoryIcon : sigil;
        }

        private MerchantStall merchantLook;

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
