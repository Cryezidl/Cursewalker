using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TCT.Gameplay
{
    // Level-1 story beats on the HUD: the bell-ringer's fall, the end of the chapter, the death card,
    // plus a debug shortcut (H) that skips the grind to the boss.
    public sealed partial class DemoExpedition
    {
        private const float VictoryCardDelay = 0.7f, VictoryCardDuration = 5.2f;
        private const float ChapterCardDuration = 6f;
        private const float DeathCardFadeOut = 0.8f;

        private float victoryAt = -100f, chapterAt = -100f;
        private bool bell1, bell2;
        private bool? memoryViewedBefore;

        private bool wasDefeated;
        private float defeatedAt = -100f, revivedAt = -100f;
        private string deathLoss;

        // ---------------------------------------------------------------- victory

        private void BeginVictoryFinale(Vector2 bossFeet)
        {
            victoryAt = Time.unscaledTime;
            bell1 = bell2 = false;
            Vector2 chest = bossFeet + Vector2.up * 2.2f;
            for (int i = 0; i < 3; i++)
                InkFx.EnemyHit(chest + Random.insideUnitCircle * 0.8f, new Vector2(Random.Range(-1f, 1f), 0.8f), true);
            InkFx.Respawn(bossFeet, chest);
            Sfx.Play("Blast", bossFeet);
        }

        private void UpdateFinale()
        {
            float since = Time.unscaledTime - victoryAt;
            if (!bell1 && since > 1.1f) { bell1 = true; RingBelfry(); }
            if (!bell2 && since > 3.4f) { bell2 = true; RingBelfry(); }

            // the chapter closes once the curse has spoken at the campfire
            string memoryId = UnlockedBelfryCurse && UnlockedBelfryCurse.unlockMemory
                ? UnlockedBelfryCurse.unlockMemory.id : null;
            bool viewed = !string.IsNullOrEmpty(memoryId) && viewedMemories.Contains(memoryId);
            if (memoryViewedBefore == false && viewed && !activeMemory)
            {
                chapterAt = Time.unscaledTime;
                Sfx.PlayUi("ZoneCard", 0.9f);
                AutoSave();
            }
            if (!activeMemory) memoryViewedBefore = viewed;
        }

        private bool BelfryMemoryPending
        {
            get
            {
                var memory = UnlockedBelfryCurse ? UnlockedBelfryCurse.unlockMemory : null;
                return memory && !string.IsNullOrWhiteSpace(memory.id) && !viewedMemories.Contains(memory.id);
            }
        }

        private float CampfireX => memoryCampfire ? memoryCampfire.position.x : hubEntry.position.x;

        // ---------------------------------------------------------------- death

        private void UpdateDeathCard()
        {
            bool defeated = fighter.Defeated;
            if (defeated && !wasDefeated)
            {
                defeatedAt = Time.unscaledTime;
                var loss = new StringBuilder();
                foreach (var item in pocket.Entries)
                {
                    int count = Mathf.CeilToInt(item.Value * DefeatLoss);
                    if (count <= 0) continue;
                    if (loss.Length > 0) loss.Append("   ·   ");
                    loss.Append($"−{count} {item.Key.displayName}");
                }
                deathLoss = loss.ToString();
            }
            if (!defeated && wasDefeated) revivedAt = Time.unscaledTime;
            wasDefeated = defeated;
        }

        private void DrawDeathCard(float width, float height)
        {
            float t = Time.unscaledTime - defeatedAt;
            float back = Time.unscaledTime - revivedAt;
            bool dying = fighter.Defeated;
            float veil = dying ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.15f) / 0.9f))
                : 1f - Mathf.Clamp01(back / DeathCardFadeOut);
            if (veil <= 0.001f) return;

            var previous = GUI.color;
            GUI.color = new Color(0.035f, 0.02f, 0.03f, 0.72f * veil);
            GUI.DrawTexture(new Rect(0f, 0f, width, height), Texture2D.whiteTexture);
            GUI.color = previous;
            if (!dying) return;

            bool lostSomething = !string.IsNullOrEmpty(deathLoss);
            DrawInkCard(width, height, "Странник пал",
                lostSomething ? "четверть добычи осталась там, где ты упал" : "карманы были пусты — пеплу нечего взять",
                lostSomething ? deathLoss : null,
                t - 0.35f, 30f, height * 0.42f, 50, true);
        }

        // ---------------------------------------------------------------- cards

        private bool StoryCardActive
        {
            get
            {
                float now = Time.unscaledTime;
                return fighter.Defeated || now - victoryAt < VictoryCardDelay + VictoryCardDuration ||
                       now - chapterAt < ChapterCardDuration;
            }
        }

        private void DrawStoryCards(float width, float height)
        {
            float v = Time.unscaledTime - victoryAt - VictoryCardDelay;
            if (v >= 0f && v <= VictoryCardDuration)
                DrawInkCard(width, height, "Звонарь повержен", "колокол замолк · проклятие крови проснулось",
                    $"+{BelfrySilverReward:N0} {Silver.displayName}", v, VictoryCardDuration, height * 0.34f, 48);

            float c = Time.unscaledTime - chapterAt;
            if (c >= 0f && c <= ChapterCardDuration)
                DrawInkCard(width, height, "Глава I завершена", "Пепельная деревня · дорога на восток откроется позже",
                    null, c, ChapterCardDuration, height * 0.34f, 48);
        }

        // ---------------------------------------------------------------- debug: straight to the boss

        private void UpdateDebugShortcut()
        {
            if (!Debug.isDebugBuild || MenuBlocksGameplay || fighter.Defeated) return;
            var keys = Keyboard.current;
            if (keys == null || !keys.hKey.wasPressedThisFrame) return;
            DebugSkipToBoss();
        }

        internal void DebugSkipToBoss()
        {

            var scythe = HarvestWeapon;
            bool ready = scythe && OwnsWeapon(scythe) && Equipped == scythe && belfryBlood >= BelfryBloodRequired;
            if (!ready)
            {
                // first press: hand over the scythe and fill the bell's blood
                if (scythe && !OwnsWeapon(scythe)) AddWeapon(scythe);
                if (scythe) Equip(scythe);
                if (belfryBlood < BelfryBloodRequired)
                {
                    belfryBlood = BelfryBloodRequired;
                    AnnounceBelfry();
                }
                fighter.RestoreHealth();
                Say("Отладка (H): коса и 1 000 крови. Нажми H ещё раз — к звоннице.");
                return;
            }
            // second press: step in front of the belfry
            if (BelfryFightActive) return;
            Vector2 spot = CheckpointPosition(new DevSnapshot { checkpoint = Checkpoint.BelfryEntrance });
            fighter.BeginEncounter(spot);
            InHub = false;
            Say(BelfryBossDefeated ? "Отладка (H): у звонницы. B — реванш со Звонарём." : "Отладка (H): у звонницы.");
        }
    }
}
