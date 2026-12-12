using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TCT.Gameplay
{
    [RequireComponent(typeof(ArenaFighter))]
    public sealed partial class DemoExpedition : MonoBehaviour
    {
        private const float DefeatDelay = 2.6f;   // long enough to read the death card
        private const float DefeatLoss = 0.25f;
        private const int BelfryBloodRequired = 1000;
        private const int BelfrySilverReward = 2000;
        private const float BelfryQuietDuration = 10f;

        [SerializeField] private WeaponDefinition starter;
        [SerializeField] private WeaponDefinition[] stock = System.Array.Empty<WeaponDefinition>();
        [SerializeField] private ResourceDefinition[] resources;
        [SerializeField] private Transform startEntry, hubEntry;
        [SerializeField] private VillageRoute route;
        [SerializeField] private DemonDefinition belfryCurse;
        private readonly List<WeaponDefinition> owned = new();
        private readonly Dictionary<WeaponDefinition, WeaponProgression> weaponProgress = new();
        private readonly ResourceWallet bank = new();
        private readonly ResourceWallet pocket = new();
        private ArenaFighter fighter;
        private PlayerController movement;
        private ExpeditionMenu menu;
        private GameMenu gameMenu;
        private VillageEnemySpawner villageSpawner;
        private BelfryBoss belfryBoss;
        private AudioSource belfryAudio;
        private AudioClip belfryBell, belfryRoar;
        private int belfryBlood;
        internal bool BelfryIntroActive => belfryBoss && belfryBoss.IntroActive;
        internal bool BelfryFightActive => belfryBoss && belfryBoss.IsAlive;
        internal bool BelfryBlocksVillageSpawns => BelfryFightActive || Time.time < belfryQuietUntil;
        internal bool BelfryBossDefeated { get; private set; }
        internal DemonDefinition UnlockedBelfryCurse => BelfryBossDefeated ? belfryCurse : null;
        private GUIStyle hudLabel;
        private Rigidbody2D body;
        private bool debug;
        private string notice;
        private float noticeUntil, lastPurchase, purchaseInterval;
        private float deathRespawnAt = -1f;
        private float belfryNoticeUntil, belfryQuietUntil, subtitleUntil, nextCurseLineAt;
        private string belfrySubtitle;
        private int curseLine;

        public bool InHub { get; private set; }
        public WeaponDefinition Equipped { get; private set; }
        public IReadOnlyList<WeaponDefinition> OwnedWeapons => owned;
        internal DemonProgression Demons { get; } = new();
        internal bool PauseBlocksGameplay => GameFlow.IsLoading || MemoryBlocksGameplay || (gameMenu && gameMenu.BlocksGameplay);
        internal bool MenuBlocksGameplay => PauseBlocksGameplay || (menu && menu.BlocksGameplay);
        internal bool CanPause => Equipped && !fighter.Defeated && !(menu && menu.BlocksGameplay);
        internal bool CanCaptureSnapshot => Equipped && !fighter.Defeated;
        internal void EndHitstop() => fighter.EndHitstop();
        public int Total(ResourceDefinition type) => bank.Count(type) + pocket.Count(type);
        internal ResourceDefinition Silver => starter.price.resource;
        internal int SilverBalance => Total(Silver);
        internal IReadOnlyList<WeaponDefinition> ShopStock => stock;
        internal bool OwnsWeapon(WeaponDefinition weapon) => owned.Contains(weapon);
        internal WeaponProgression ProgressFor(WeaponDefinition weapon) => weaponProgress[weapon];

        private bool AtHubPosition => route.IsHub(body.position.x);
        internal bool CanUseWeaponServices => AtHubPosition && !BelfryFightActive && !fighter.Defeated;

        internal int UpgradePrice(WeaponDefinition weapon, WeaponUpgrade upgrade, out bool discounted)
        {
            int level = ProgressFor(weapon).Level(upgrade);
            int price = weapon.UpgradeCurve(upgrade).PriceAt(level);
            discounted = false;
            if (WeaponProgression.IsCommon(upgrade))
            {
                foreach (var other in owned)
                {
                    if (other == weapon || ProgressFor(other).Level(upgrade) <= level) continue;
                    discounted = true;
                    return price / 2 + price % 2;
                }
            }
            return price;
        }

        internal bool TryUpgradeWeapon(WeaponDefinition weapon, WeaponUpgrade upgrade)
        {
            if (!CanUseWeaponServices || !weapon || !weaponProgress.TryGetValue(weapon, out var progress))
                return false;

            var curve = weapon.UpgradeCurve(upgrade);
            int level = progress.Level(upgrade);
            if (level >= curve.maxLevel || !progress.MeetsPrerequisites(upgrade)) return false;
            int price = UpgradePrice(weapon, upgrade, out _);
            if (!TrySpend(new ResourceAmount { resource = Silver, amount = price })) return false;

            progress.Advance(upgrade);
            if (weapon == Equipped && upgrade is WeaponUpgrade.Damage or WeaponUpgrade.Tempering) ApplyWeaponDamage();
            return true;
        }

        private void Awake()
        {
            if (!belfryCurse)
                belfryCurse = Resources.Load<DemonDefinition>("BelfryBloodCurse");
            if (!belfryCurse)
                Debug.LogError("The Belfry Blood Curse definition could not be loaded.", this);

            fighter = GetComponent<ArenaFighter>();
            movement = GetComponent<PlayerController>();
            menu = GetComponent<ExpeditionMenu>();
            body = GetComponent<Rigidbody2D>();
            gameMenu = gameObject.AddComponent<GameMenu>();
            gameMenu.Bind(this);
        }

        private void Start()
        {
            villageSpawner = route.GetComponentInChildren<VillageEnemySpawner>();
            Restart();
            ClearDeathTraces();
            var snapshot = GameFlow.TakeSnapshot() ?? LoadPersistentSave();
            if (snapshot != null) RestoreSnapshot(snapshot);
        }

        private void Restart()
        {
            CloseMemory();
            viewedMemories.Clear();
            EndBelfryFight();
            belfryBlood = 0;
            belfryNoticeUntil = belfryQuietUntil = subtitleUntil = nextCurseLineAt = 0f;
            curseLine = 0;
            BelfryBossDefeated = false;
            if (belfryAudio) belfryAudio.Stop();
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
            if (villageSpawner) villageSpawner.ResetSpawns();
            else
                foreach (var enemy in FindObjectsByType<BloodEnemy>(FindObjectsSortMode.None))
                    enemy.ResetEncounter();
            Say("В хабе ждёт торговец сталью.");
        }

        private void Update()
        {
            if (activeMemory)
            {
                UpdateMemory();
                return;
            }
            if (MenuBlocksGameplay) return;
            var keys = Keyboard.current;
            if (Debug.isDebugBuild && keys != null)
            {
                if (keys.rKey.wasPressedThisFrame)
                {
                    GameFlow.StartGame(DevSaveService.CleanStart());
                    return;
                }
                if (keys.f3Key.wasPressedThisFrame) debug = !debug;
            }
            if (fighter.Defeated)
            {
                EndBelfryFight();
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

            UpdateBelfryFight(Keyboard.current?.bKey.wasPressedThisFrame == true);
            bool atHub = AtHubPosition && !BelfryFightActive;
            if (atHub != InHub)
            {
                InHub = atHub;
                if (InHub) DepositAtHub();
                else if (route.IsRoad(body.position.x)) Say("Деревня сразу за аркой.");
            }
            if (InHub) TryShowHubMemory();
        }

        private void DepositAtHub()
        {
            if (villageSpawner) villageSpawner.ResetSpawns();
            pocket.DepositInto(bank);
            fighter.RestoreHealth();
            Say("Хаб. Добыча перенесена в кошелёк.");
            AutoSave();
        }

        private void RespawnAfterDefeat()
        {
            Vector2 deathSpot = DeathSpot();
            var lost = pocket.RemoveFraction(DefeatLoss);
            DropDeathTrace(deathSpot, lost);
            Respawn();

            var message = new StringBuilder("Возрождение у костра");
            foreach (var item in lost.Entries)
                message.Append($"  ·  −{item.Value} {item.Key.displayName}");
            Say(message.ToString());
        }

        private void Respawn()
        {
            EndBelfryFight();
            deathRespawnAt = -1f;
            InHub = true;
            fighter.BeginEncounter(hubEntry.position);
            DepositAtHub();
        }

        public void Collect(ResourceDefinition resource, int count)
        {
            Sfx.Play("Pickup", body.position, 0.7f);
            (AtHubPosition ? bank : pocket).Add(resource, count);
            if (Time.time >= belfryNoticeUntil)
                Say($"+{count} · {resource.displayName}");
        }

        internal void RecordBelfryHarvest(KillingBlow blow, ResourceWallet drops)
        {
            if (!blow.Weapon || blow.Weapon.Ability != WeaponAbility.Hook || !blow.Weapon.harvestResource) return;
            int amount = drops.Count(blow.Weapon.harvestResource);
            if (amount <= 0) return;
            if (BelfryBossDefeated && Time.time >= nextCurseLineAt) SpeakBloodCurse();
            if (belfryBlood >= BelfryBloodRequired) return;
            belfryBlood = Mathf.Min(BelfryBloodRequired, belfryBlood + amount);
            if (belfryBlood == BelfryBloodRequired) AnnounceBelfry();
        }

        private void AnnounceBelfry()
        {
            RingBelfry();
            Say("Колокол звонит. Иди к звоннице.");
            belfryNoticeUntil = noticeUntil;
        }

        private void UpdateBelfryFight(bool rematch = false)
        {
            if ((BelfryBossDefeated && !rematch) || belfryBoss || belfryBlood < BelfryBloodRequired ||
                !route.IsBossArena(body.position.x) || Time.timeScale <= 0f) return;

            InHub = false;
            belfryBoss = new GameObject("Кровавый Звонарь").AddComponent<BelfryBoss>();
            belfryBoss.Begin(this, fighter, route, villageSpawner);
        }

        private void EndBelfryFight()
        {
            if (!belfryBoss) return;
            belfryBoss.End();
            belfryBoss = null;
        }

        internal void DefeatBelfryBoss(BelfryBoss boss)
        {
            if (!boss || boss != belfryBoss || fighter.Defeated) return;
            AwardBelfryVictory();
        }

        private void AwardBelfryVictory()
        {
            if (BelfryBossDefeated)
            {
                EndBelfryFight();
                belfryQuietUntil = Time.time + BelfryQuietDuration;
                return;
            }
            BeginVictoryFinale(belfryBoss ? (Vector2)belfryBoss.transform.position : new Vector2(route.BellX, route.RoadSurface));
            belfryBlood = BelfryBloodRequired;
            BelfryBossDefeated = true;
            GrantBaseArteries();
            belfryQuietUntil = Time.time + BelfryQuietDuration;
            EndBelfryFight();
            SpeakBloodCurse();
            bank.Add(Silver, BelfrySilverReward);
            Say(CurseText("victory"));
            AutoSave();
        }

        internal string CurseText(string key) => gameMenu.Text("curse." + key);

        private void GrantBaseArteries()
        {
            if (!UnlockedBelfryCurse) return;
            Demons.RestoreNode(belfryCurse, "fan");
            Demons.RestoreNode(belfryCurse, "circle");
        }

        internal bool HasArtery(string id) => UnlockedBelfryCurse && Demons.IsUnlocked(belfryCurse, id);

        internal void SpeakBelfry(string line)
        {
            belfrySubtitle = line;
            subtitleUntil = Time.time + 3f;
        }

        private void SpeakBloodCurse()
        {
            var curse = UnlockedBelfryCurse;
            if (!curse || curse.spokenLines.Length == 0) return;
            SpeakBelfry($"{curse.displayName} — {curse.spokenLines[curseLine]}");
            curseLine = (curseLine + 1) % curse.spokenLines.Length;
            nextCurseLineAt = Time.time + 12f;
        }

        private void EnsureBelfryAudio()
        {
            if (belfryAudio) return;
            belfryAudio = gameObject.AddComponent<AudioSource>();
            belfryAudio.playOnAwake = false;
            belfryAudio.spatialBlend = 0f;
        }

        internal void RingBelfry()
        {
            EnsureBelfryAudio();
            if (!belfryBell)
            {
                const int sampleRate = 22050;
                var samples = new float[sampleRate * 3];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / sampleRate;
                    float p = 2f * Mathf.PI * t;
                    float attack = Mathf.Clamp01(t / 0.009f);
                    samples[i] = attack * (0.25f * Mathf.Sin(98f * p) * Mathf.Exp(-1.6f * t) +
                        0.17f * Mathf.Sin(243f * p) * Mathf.Exp(-2.2f * t) +
                        0.12f * Mathf.Sin(405f * p) * Mathf.Exp(-3.8f * t) +
                        0.08f * Mathf.Sin(542f * p) * Mathf.Exp(-5.4f * t));
                }
                belfryBell = AudioClip.Create("Колокол звонницы", samples.Length, 1, sampleRate, false);
                belfryBell.SetData(samples, 0);
            }
            belfryAudio.PlayOneShot(belfryBell, 0.73f * GameSettings.Effects);
        }

        internal void RoarBelfry()
        {
            EnsureBelfryAudio();
            if (!belfryRoar)
            {
                const int sampleRate = 22050;
                var samples = new float[sampleRate];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / sampleRate;
                    float p = 2f * Mathf.PI * t;
                    float phase = p * (145f - 52f * t) + 1.2f * Mathf.Sin(p * 33f);
                    float envelope = Mathf.Clamp01(t / 0.045f) * (1f - t) * (1f - t);
                    samples[i] = envelope * (0.25f * Mathf.Sin(phase) +
                        0.15f * Mathf.Sin(phase * 2.98f) + 0.12f * Mathf.Sin(phase * 5.13f));
                }
                belfryRoar = AudioClip.Create("Кровавый крик", samples.Length, 1, sampleRate, false);
                belfryRoar.SetData(samples, 0);
            }
            belfryAudio.PlayOneShot(belfryRoar, 0.8f * GameSettings.Effects);
        }

        private void OnDisable() => CloseMemory();

        private void OnDestroy()
        {
            EndBelfryFight();
            if (belfryBell) Destroy(belfryBell);
            if (belfryRoar) Destroy(belfryRoar);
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
            if (activeMemory)
            {
                DrawMemory();
                return;
            }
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
            string area = route.AreaName(body.position.x);
            TrackZone(area);
            var playerPanel = new Rect(14f, 14f, 422f, 142f);
            DrawHudPanel(playerPanel, new Color(0.026f, 0.027f, 0.06f, 0.88f));
            if (!InkReady) DrawHudBox(new Rect(14, 14, 422, 2), new Color(0.69f, 0.51f, 0.33f, 0.9f));
            DrawAreaTitle(new Rect(26, 19, 399, 24), area);
            DrawHudBar(new Rect(26, 49, 146, 6), fighter.Health / Mathf.Max(1f, fighter.MaxHealth),
                InkReady ? new Color(0.6f, 0.09f, 0.13f) : new Color(0.78f, 0.29f, 0.37f), new Color(0.27f, 0.23f, 0.34f, 0.94f));
            DrawHudLabel(new Rect(182, 38, 244, 24), $"{fighter.Health:0} HP   ·   {Equipped.displayName}");
            var amounts = new StringBuilder();
            foreach (var resource in resources)
                amounts.Append($"{resource.displayName} {Total(resource):N0}     ");
            DrawHudLabel(new Rect(26, 60, 399, 20), amounts.ToString());
            DrawHealingHud();
            DrawHudLabel(new Rect(26, 105, 399, 22), CurrentObjective());

            if (Time.time < noticeUntil && !fighter.Defeated)
                DrawHudLabel(new Rect(26, 127, 399, 21), notice);

            DrawBelfryHud(width, playerPanel);
            if (Time.time < subtitleUntil)
            {
                float subtitleWidth = Mathf.Min(510f, width - 48f);
                var subtitle = new Rect((width - subtitleWidth) * 0.5f, height - 160f, subtitleWidth, 28f);
                DrawHudPanel(subtitle, new Color(0.026f, 0.027f, 0.06f, 0.88f));
                subtitle.xMin += 12f;
                DrawHudLabel(subtitle, belfrySubtitle, true);
            }
            DrawWeaponAbilityHud(width, height);
            DrawGoalPointer(width, height);
            DrawZoneCard(width, height);
            DrawStoryCards(width, height);
            DrawDeathCard(width, height);

            const string controls = "A/D · движение   Пробел · двойной прыжок   ЛКМ/J · комбо   ПКМ · блок   Q · круговой   E · оружие   1 · захват   Shift/K · рывок   F · торг   I · инвентарь   Esc · пауза";
            DrawHudPanel(new Rect(14, height - 33, Mathf.Min(1090, width - 28), 25), new Color(0.026f, 0.027f, 0.06f, 0.88f));
            DrawHudLabel(new Rect(24, height - 33, Mathf.Min(1070, width - 48), 25), controls);

            if (!debug) return;
            GUILayout.BeginArea(new Rect(14, 216, 370, 255), GUI.skin.box);
            GUILayout.Label($"Отладка · {movement.State}, x={body.position.x:0.0}");
            GUILayout.Label($"Интервал покупки: {purchaseInterval:F1} с");
            if (villageSpawner)
                GUILayout.Label($"Деревня {villageSpawner.CombatPressure:P0} · бой {villageSpawner.CombatTime:F0} с · рядом {villageSpawner.NearbyCount}/{villageSpawner.AliveCount}");
            foreach (var resource in resources)
                if (GUILayout.Button($"+10 · {resource.displayName}")) (AtHubPosition ? bank : pocket).Add(resource, 10);
            if (!BelfryBossDefeated && !fighter.Defeated)
            {
                if (GUILayout.Button(gameMenu.Text("debug.resetBlood")))
                {
                    EndBelfryFight();
                    belfryBlood = 0;
                    belfryNoticeUntil = noticeUntil = 0f;
                    if (belfryAudio) belfryAudio.Stop();
                }
                if (belfryBlood < BelfryBloodRequired && GUILayout.Button(gameMenu.Text("debug.fillBlood")))
                {
                    belfryBlood = BelfryBloodRequired;
                    AnnounceBelfry();
                }
                if (GUILayout.Button(gameMenu.Text("debug.win"))) AwardBelfryVictory();
            }
            GUILayout.EndArea();
        }

        private void DrawBelfryHud(float width, Rect playerPanel)
        {
            var red = new Color(0.73f, 0.16f, 0.28f);
            var background = new Color(0.026f, 0.027f, 0.06f, 0.88f);
            var track = new Color(0.27f, 0.15f, 0.24f, 0.94f);
            if (BelfryFightActive)
            {
                float barWidth = Mathf.Min(510f, width - 48f);
                float left = (width - barWidth) * 0.5f;
                float top = left >= playerPanel.xMax + 28f ? playerPanel.yMin : playerPanel.yMax + 22f;
                DrawHudPanel(new Rect(left, top, barWidth, 47f), background);
                DrawHudLabel(new Rect(left + 12f, top + 1f, 185f, 24f), "Кровавый Звонарь", true);
                DrawHudLabel(new Rect(left + 197f, top + 1f, barWidth - 209f, 24f), belfryBoss.Cue);
                DrawHudBar(new Rect(left + 12f, top + 30f, barWidth - 24f, 8f), belfryBoss.Health / BelfryBoss.MaxHealth, red, track);
                return;
            }
            if (BelfryBossDefeated) return;

            DrawHudPanel(new Rect(14f, 162f, 422f, 43f), background);
            bool ready = belfryBlood >= BelfryBloodRequired;
            string label = ready ? $"{BelfryBloodRequired:N0} / {BelfryBloodRequired:N0} крови · Иди к звоннице" :
                $"Кровь за добивания косой · {belfryBlood:N0} / {BelfryBloodRequired:N0}";
            DrawHudLabel(new Rect(26f, 164f, 398f, 21f), label, ready);
            DrawHudBar(new Rect(26f, 190f, 398f, 6f), (float)belfryBlood / BelfryBloodRequired, red, track);
        }

        private void DrawWeaponAbilityHud(float width, float height)
        {
            if (!ProgressFor(Equipped).AbilityUnlocked || Equipped.Ability == WeaponAbility.None) return;

            float cooldown = fighter.HookCooldownRemaining;
            bool hookEquipped = Equipped.Ability == WeaponAbility.Hook;
            string action = hookEquipped
                ? cooldown > 0f ? $"Хук · {cooldown:0.0} с" : "E · Хук"
                : "E · Удар в рывке";
            DrawHudPanel(new Rect(width - 254, height - 66, 240, 26), new Color(0.026f, 0.027f, 0.06f, 0.88f));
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

            DrawHudBar(new Rect(315, 90, 105, 6), (float)fighter.HealingCharge / fighter.MaxHealingCharge,
                InkReady ? new Color(0.27f, 0.42f, 0.33f) : new Color(0.46f, 0.74f, 0.56f), new Color(0.27f, 0.23f, 0.34f, 0.94f));
        }

        private string CurrentObjective()
        {
            if (fighter.Defeated) return "Поражение. Возрождение у костра…";
            if (BelfryFightActive) return BelfryIntroActive ? "Звонарь поглощает монстров" : "Срази Кровавого Звонаря";
            string goal = GoalObjective();
            if (goal != null) return goal;
            float x = body.position.x;
            if (route.IsStartingArea(x)) return "Хаб →";
            if (InHub) return "Торговец сталью · F — торговать";
            if (route.IsRoad(x)) return "← Хаб       Вражеская деревня →";
            if (route.IsVillage(x)) return "← Дорога к хабу       Арена босса →";
            if (route.IsBossArena(x))
            {
                if (BelfryBossDefeated) return CurseText("rematch");
                return belfryBlood >= BelfryBloodRequired ? "Звонарь пробуждается…" : "Добивай врагов косой, чтобы вызвать Звонаря";
            }
            return "Продолжение маршрута в разработке.";
        }

        private void DrawHudLabel(Rect rect, string value, bool bold = false)
        {
            ApplyHudLabelStyle(bold);
            FitHudLabel(rect, value);
            GUI.Label(rect, value, hudLabel);
            hudLabel.fontSize = 15;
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
