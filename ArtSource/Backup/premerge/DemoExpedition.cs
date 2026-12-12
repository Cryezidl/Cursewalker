using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TCT.Gameplay
{
    [RequireComponent(typeof(ArenaFighter))]
    public sealed class DemoExpedition : MonoBehaviour
    {
        private const float DefeatDelay = 0.9f;
        private const float DefeatLoss = 0.25f;

        [SerializeField] private WeaponDefinition starter;
        [SerializeField] private WeaponDefinition[] stock = System.Array.Empty<WeaponDefinition>();
        [SerializeField] private ResourceDefinition[] resources;
        [SerializeField] private Transform startEntry, hubEntry;
        [SerializeField] private VillageRoute route;
        private readonly List<WeaponDefinition> owned = new();
        private readonly Dictionary<WeaponDefinition, WeaponProgression> weaponProgress = new();
        private readonly ResourceWallet bank = new();
        private readonly ResourceWallet pocket = new();
        private ArenaFighter fighter;
        private PlayerController movement;
        private ExpeditionMenu menu;
        private GUIStyle hudLabel;
        private Rigidbody2D body;
        private bool debug;
        private string notice;
        private float noticeUntil, lastPurchase, purchaseInterval;
        private float deathRespawnAt = -1f;

        public bool InHub { get; private set; }
        public WeaponDefinition Equipped { get; private set; }
        public IReadOnlyList<WeaponDefinition> OwnedWeapons => owned;
        internal DemonProgression Demons { get; } = new();
        internal bool MenuBlocksGameplay => menu && menu.BlocksGameplay;
        public int Total(ResourceDefinition type) => bank.Count(type) + pocket.Count(type);
        private ResourceDefinition Silver => starter.price.resource;
        internal int SilverBalance => Total(Silver);
        internal IReadOnlyList<WeaponDefinition> ShopStock => stock;
        internal bool OwnsWeapon(WeaponDefinition weapon) => owned.Contains(weapon);
        internal WeaponProgression ProgressFor(WeaponDefinition weapon) => weaponProgress[weapon];

        private bool AtHubPosition => route.IsHub(body.position.x);
        internal bool CanUseWeaponServices => AtHubPosition && !fighter.Defeated;

        internal bool TryUpgradeWeapon(WeaponDefinition weapon, WeaponUpgrade upgrade)
        {
            if (!CanUseWeaponServices || !weapon || !weaponProgress.TryGetValue(weapon, out var progress))
                return false;

            var curve = weapon.UpgradeCurve(upgrade);
            int level = progress.Level(upgrade);
            if (level >= curve.maxLevel ||
                !TrySpend(new ResourceAmount { resource = Silver, amount = curve.PriceAt(level) })) return false;

            progress.Advance(upgrade);
            if (weapon == Equipped && upgrade == WeaponUpgrade.Damage) ApplyWeaponDamage();
            return true;
        }

        private void Awake()
        {
            fighter = GetComponent<ArenaFighter>();
            movement = GetComponent<PlayerController>();
            menu = GetComponent<ExpeditionMenu>();
            body = GetComponent<Rigidbody2D>();
        }

        private void Start() => Restart();

        private void Restart()
        {
            bank.Clear();
            pocket.Clear();
            owned.Clear();
            weaponProgress.Clear();
            Demons.Clear();
            AddWeapon(starter);
            Equip(starter);
            lastPurchase = Time.time;
            purchaseInterval = 0;
            deathRespawnAt = -1f;
            InHub = false;
            fighter.BeginEncounter(startEntry.position);
            var spawner = route.GetComponentInChildren<VillageEnemySpawner>();
            if (spawner) spawner.ResetSpawns();
            else
                foreach (var enemy in FindObjectsByType<BloodEnemy>(FindObjectsSortMode.None))
                    enemy.ResetEncounter();
            Say("В хабе ждёт торговец сталью.");
        }

        private void Update()
        {
            if (MenuBlocksGameplay) return;
            var keys = Keyboard.current;
            if (keys != null && keys.rKey.wasPressedThisFrame) { Restart(); return; }
            if (keys != null && keys.f3Key.wasPressedThisFrame) debug = !debug;
            if (fighter.Defeated)
            {
                if (body.position.y < -6f)
                {
                    RespawnAfterDefeat();
                    return;
                }
                if (deathRespawnAt < 0f && movement.IsGrounded)
                    deathRespawnAt = Time.time + DefeatDelay;
                if (deathRespawnAt >= 0f && Time.time >= deathRespawnAt) RespawnAfterDefeat();
                return;
            }
            if (body.position.y < -6f)
            {
                if (InHub) Respawn();
                else RespawnAfterDefeat();
                return;
            }

            bool atHub = AtHubPosition;
            if (atHub != InHub)
            {
                InHub = atHub;
                if (InHub) DepositAtHub();
                else if (route.IsRoad(body.position.x)) Say("Деревня сразу за аркой.");
            }
        }

        private void DepositAtHub()
        {
            pocket.DepositInto(bank);
            fighter.RestoreHealth();
            Say("Хаб. Добыча перенесена в кошелёк.");
        }

        private void RespawnAfterDefeat()
        {
            var lost = pocket.RemoveFraction(DefeatLoss);
            Respawn();

            var message = new StringBuilder("Возрождение у костра");
            foreach (var item in lost.Entries)
                message.Append($"  ·  −{item.Value} {item.Key.displayName}");
            Say(message.ToString());
        }

        private void Respawn()
        {
            deathRespawnAt = -1f;
            InHub = true;
            fighter.BeginEncounter(hubEntry.position);
            DepositAtHub();
        }

        public void Collect(ResourceDefinition resource, int count)
        {
            (AtHubPosition ? bank : pocket).Add(resource, count);
            Say($"+{count} · {resource.displayName}");
        }

        internal bool TryBuyWeapon(WeaponDefinition weapon)
        {
            if (!CanUseWeaponServices || !weapon || OwnsWeapon(weapon) ||
                System.Array.IndexOf(stock, weapon) < 0 || !TrySpend(weapon.price)) return false;

            AddWeapon(weapon);
            purchaseInterval = Time.time - lastPurchase;
            lastPurchase = Time.time;
            Say($"Куплено: {weapon.displayName}");
            return true;
        }

        public bool TryEquip(WeaponDefinition weapon)
        {
            if (!weapon || !owned.Contains(weapon)) return false;
            Equip(weapon);
            return true;
        }

        internal bool CanAfford(ResourceAmount cost) =>
            cost.amount == 0 || (cost.amount > 0 && cost.resource && Total(cost.resource) >= cost.amount);

        internal bool TrySpend(ResourceAmount cost)
        {
            if (!CanAfford(cost)) return false;
            if (cost.amount == 0) return true;
            int fromPocket = Mathf.Min(pocket.Count(cost.resource), cost.amount);
            if (fromPocket > 0)
                pocket.TryPay(new ResourceAmount { resource = cost.resource, amount = fromPocket });
            if (fromPocket < cost.amount)
                bank.TryPay(new ResourceAmount { resource = cost.resource, amount = cost.amount - fromPocket });
            return true;
        }

        private void AddWeapon(WeaponDefinition weapon)
        {
            owned.Add(weapon);
            weaponProgress.Add(weapon, new WeaponProgression());
        }

        private void Equip(WeaponDefinition weapon)
        {
            Equipped = weapon;
            ApplyWeaponDamage();
            Say($"Экипировано: {weapon.displayName}");
        }

        private void ApplyWeaponDamage() => GetComponent<Player>().Stats.SetBase(
            TCT.Core.StatsType.AttackDamage, ProgressFor(Equipped).Damage(Equipped));

        private void Say(string text)
        {
            notice = text;
            noticeUntil = Time.time + 2.5f;
        }

        private void OnGUI()
        {
            if (!Equipped || MenuBlocksGameplay) return;
            hudLabel ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset()
            };
            hudLabel.fontSize = 15;
            var oldMatrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 900f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            try
            {
                DrawHud(Screen.width / scale, Screen.height / scale);
            }
            finally
            {
                GUI.matrix = oldMatrix;
            }
        }

        private void DrawHud(float width, float height)
        {
            DrawHudBox(new Rect(14, 14, 422, 142), new Color(0.026f, 0.027f, 0.06f, 0.88f));
            DrawHudBox(new Rect(14, 14, 422, 2), new Color(0.69f, 0.51f, 0.33f, 0.9f));
            DrawHudLabel(new Rect(26, 19, 399, 24), route.AreaName(body.position.x), true);
            DrawHudBox(new Rect(26, 49, 146, 6), new Color(0.27f, 0.23f, 0.34f, 0.94f));
            DrawHudBox(new Rect(26, 49, 146 * Mathf.Clamp01(fighter.Health / Mathf.Max(1f, fighter.MaxHealth)), 6),
                new Color(0.78f, 0.29f, 0.37f));
            DrawHudLabel(new Rect(182, 38, 244, 24), $"{fighter.Health:0} HP   ·   {Equipped.displayName}");
            var amounts = new StringBuilder();
            foreach (var resource in resources)
                amounts.Append($"{resource.displayName} {Total(resource):N0}     ");
            DrawHudLabel(new Rect(26, 60, 399, 20), amounts.ToString());
            DrawHealingHud();
            DrawHudLabel(new Rect(26, 105, 399, 22), CurrentObjective());

            if (Time.time < noticeUntil && !fighter.Defeated)
                DrawHudLabel(new Rect(26, 127, 399, 21), notice);

            DrawWeaponAbilityHud(width, height);

            const string controls = "A/D · движение    Пробел · двойной прыжок    ЛКМ/J · комбо    ПКМ · блок    1 · круговой    Shift/K · рывок    E · торг    I · меню    R · сброс";
            DrawHudBox(new Rect(14, height - 33, Mathf.Min(1090, width - 28), 25), new Color(0.026f, 0.027f, 0.06f, 0.88f));
            DrawHudLabel(new Rect(24, height - 33, Mathf.Min(1070, width - 48), 25), controls);

            if (!debug) return;
            GUILayout.BeginArea(new Rect(14, 198, 280, 184), GUI.skin.box);
            GUILayout.Label($"Отладка · {movement.State}, x={body.position.x:0.0}");
            GUILayout.Label($"Интервал покупки: {purchaseInterval:F1} с");
            foreach (var resource in resources)
                if (GUILayout.Button($"+10 · {resource.displayName}")) (AtHubPosition ? bank : pocket).Add(resource, 10);
            GUILayout.EndArea();
        }

        private void DrawWeaponAbilityHud(float width, float height)
        {
            if (!ProgressFor(Equipped).AbilityUnlocked || Equipped.Ability == WeaponAbility.None) return;

            float cooldown = fighter.HookCooldownRemaining;
            bool hookEquipped = Equipped.Ability == WeaponAbility.Hook;
            string action = hookEquipped
                ? cooldown > 0f ? $"Хук · {cooldown:0.0} с" : "2 · Хук"
                : "Shift / K · Удар в рывке";
            DrawHudBox(new Rect(width - 254, height - 66, 240, 26), new Color(0.026f, 0.027f, 0.06f, 0.88f));
            DrawHudLabel(new Rect(width - 244, height - 66, 220, 26), action, !hookEquipped || cooldown <= 0f);
        }

        private void DrawHealingHud()
        {
            string charge = $"Заряд {fighter.HealingCharge}/{fighter.MaxHealingCharge}";
            float cooldown = fighter.HealingCooldownRemaining;
            string action = fighter.IsHealing ? "Лечение…" :
                cooldown > 0f ? $"Лечение через {cooldown:0.0} с" : "Ctrl — лечение";
            bool ready = fighter.IsHealing ||
                (cooldown <= 0f && fighter.HealingCharge > 0 && fighter.Health < fighter.MaxHealth);
            DrawHudLabel(new Rect(26, 82, 285, 20), $"{charge}   ·   {action}", ready);

            var bar = new Rect(315, 90, 105, 6);
            DrawHudBox(bar, new Color(0.27f, 0.23f, 0.34f, 0.94f));
            bar.width *= (float)fighter.HealingCharge / fighter.MaxHealingCharge;
            DrawHudBox(bar, new Color(0.46f, 0.74f, 0.56f));
        }

        private string CurrentObjective()
        {
            if (fighter.Defeated) return "Поражение. Возрождение у костра…";
            float x = body.position.x;
            if (route.IsStartingArea(x)) return "Хаб →";
            if (InHub) return "Торговец сталью · E — торговать";
            if (route.IsRoad(x)) return "← Хаб       Вражеская деревня →";
            if (route.IsVillage(x)) return "← Дорога к хабу       Арена босса →";
            if (route.IsBossArena(x)) return "Дорога в следующие уровни →";
            return "Продолжение маршрута в разработке.";
        }

        private void DrawHudLabel(Rect rect, string value, bool bold = false)
        {
            hudLabel.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            hudLabel.normal.textColor = bold ? new Color(0.96f, 0.82f, 0.61f) : new Color(0.92f, 0.91f, 0.95f);
            GUI.Label(rect, value, hudLabel);
        }

        private static void DrawHudBox(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

    }
}
