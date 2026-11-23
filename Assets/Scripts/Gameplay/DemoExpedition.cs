using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TCT.Gameplay
{
    [RequireComponent(typeof(ArenaFighter))]
    public sealed class DemoExpedition : MonoBehaviour
    {
        [SerializeField] private WeaponDefinition starter;
        [SerializeField] private WeaponDefinition[] stock;
        [SerializeField] private ResourceDefinition[] resources;
        [SerializeField] private Transform hubEntry, merchant, hubGate, arenaEntry;
        [SerializeField] private ArenaSentinel sentinel;
        private readonly List<WeaponDefinition> owned = new();
        private readonly ResourceWallet bank = new();
        private readonly ResourceWallet pocket = new();
        private ArenaFighter fighter;
        private Rigidbody2D body;
        private int offer;
        private bool debug;
        private string notice;
        private float noticeUntil, lastPurchase, purchaseInterval;

        public bool InHub { get; private set; }
        public WeaponDefinition Equipped { get; private set; }
        public int Total(ResourceDefinition type) => bank.Count(type) + pocket.Count(type);

        private void Awake()
        {
            fighter = GetComponent<ArenaFighter>();
            body = GetComponent<Rigidbody2D>();
        }

        private void Start() => Restart();

        private void Restart()
        {
            bank.Clear();
            pocket.Clear();
            owned.Clear();
            owned.Add(starter);
            Equip(starter);
            lastPurchase = Time.time;
            purchaseInterval = 0;
            offer = 0;
            EnterHub();
            Say("Торговец слева, выход на арену справа.");
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.rKey.wasPressedThisFrame) { Restart(); return; }
            if (keys.f3Key.wasPressedThisFrame) debug = !debug;
            if (transform.position.y < -5f || (fighter.Defeated && keys.eKey.wasPressedThisFrame))
            {
                EnterHub();
                return;
            }
            if (fighter.Defeated) return;
            if (keys.qKey.wasPressedThisFrame && owned.Count > 1)
                Equip(owned[(owned.IndexOf(Equipped) + 1) % owned.Count]);
            if (AtMerchant && keys.tabKey.wasPressedThisFrame && stock.Length > 0)
                offer = (offer + 1) % stock.Length;
            if (!keys.eKey.wasPressedThisFrame) return;
            if (AtMerchant && stock.Length > 0) Trade(stock[offer]);
            else if (InHub && Near(hubGate)) Depart();
            else if (!InHub && Near(arenaEntry)) EnterHub();
        }

        private bool Near(Transform point) =>
            ((Vector2)(body.position - (Vector2)point.position)).sqrMagnitude <= 2.25f;
        private bool AtMerchant => InHub && Near(merchant);

        private void EnterHub()
        {
            pocket.DepositInto(bank);
            InHub = true;
            sentinel.gameObject.SetActive(false);
            fighter.BeginEncounter(hubEntry.position);
            Say("Хаб. Собранные ресурсы в кошельке.");
        }

        private void Depart()
        {
            InHub = false;
            sentinel.gameObject.SetActive(true);
            sentinel.ResetEncounter();
            fighter.BeginEncounter(arenaEntry.position);
            Say("Возврат в хаб — у входа на арену.");
        }

        public void Collect(ResourceDefinition resource, int count)
        {
            pocket.Add(resource, count);
            Say($"+{count} · {resource.displayName}");
        }

        private void Trade(WeaponDefinition weapon)
        {
            if (owned.Contains(weapon)) { Equip(weapon); return; }
            if (!bank.TryPay(weapon.price))
            {
                Say($"Не хватает ресурса: {weapon.price.resource.displayName}.");
                return;
            }
            owned.Add(weapon);
            purchaseInterval = Time.time - lastPurchase;
            lastPurchase = Time.time;
            Equip(weapon);
        }

        private void Equip(WeaponDefinition weapon)
        {
            Equipped = weapon;
            GetComponent<Player>().Stats.SetBase(TCT.Core.StatsType.AttackDamage, weapon.baseDamage);
            Say($"Экипировано: {weapon.displayName}");
        }

        private void Say(string text)
        {
            notice = text;
            noticeUntil = Time.time + 2.5f;
        }

        private void OnGUI()
        {
            if (!Equipped) return;
            GUILayout.BeginArea(new Rect(12, 52, Mathf.Min(560, Screen.width-24), 180), GUI.skin.box);
            GUILayout.Label($"{(InHub ? "Хаб" : "Арена")}    Здоровье: {fighter.Health:0}    Оружие: {Equipped.displayName}");
            var amounts = new StringBuilder();
            foreach (var resource in resources)
                amounts.Append($"{resource.displayName}: {Total(resource)}     ");
            GUILayout.Label(amounts.ToString());
            if (AtMerchant && stock.Length > 0)
            {
                var weapon = stock[offer];
                GUILayout.Label($"Торговец · {weapon.displayName}     {weapon.description}");
                GUILayout.Label(owned.Contains(weapon) ? "E — экипировать" :
                    $"E — купить за {weapon.price.amount} ({weapon.price.resource.displayName})");
                if (stock.Length > 1) GUILayout.Label("Tab — следующий товар");
            }
            else if (fighter.Defeated) GUILayout.Label("Поражение. E — вернуться в хаб.");
            else if (InHub) GUILayout.Label(Near(hubGate) ? "E — выйти на арену" : "← Торговец       Арена →");
            else GUILayout.Label(Near(arenaEntry) ? "E — вернуться в хаб" :
                sentinel.IsAlive ? $"Страж: {sentinel.Health:0}    Золотая вспышка — замах." : "Собери добычу и вернись ко входу слева.");
            if (Time.time < noticeUntil) GUILayout.Label(notice);
            GUILayout.EndArea();
            GUI.Box(new Rect(10, Screen.height-36, Mathf.Min(780,Screen.width-20),28),
                "A/D · ходьба    Ctrl · бег    Пробел · прыжок    J/ЛКМ · удар    Q · смена оружия    E · действие    R · полный сброс");
            if (!debug) return;
            GUILayout.BeginArea(new Rect(12,235,280,200), GUI.skin.box);
            GUILayout.Label($"Отладка · интервал покупки: {purchaseInterval:F1} с");
            foreach (var resource in resources)
                if (GUILayout.Button($"+10 · {resource.displayName}")) (InHub ? bank : pocket).Add(resource,10);
            GUILayout.EndArea();
        }
    }
}
