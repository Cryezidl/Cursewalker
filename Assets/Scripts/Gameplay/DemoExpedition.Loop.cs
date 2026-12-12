using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace TCT.Gameplay
{
    // Run loop glue: death traces, the persistent autosave, and the goal pointer.
    public sealed partial class DemoExpedition
    {
        private const float TraceLifetime = 240f;
        private const int MaxTraces = 3;
        private const float HubSaveInterval = 15f;

        private readonly List<DeathTrace> traces = new();
        private Vector2 lastSafeFeet;
        private bool hasSafeFeet;
        private float nextHubSave;
        private Transform merchantSpot;
        private WeaponDefinition harvestWeapon;
        private float goalTargetX;
        private bool goalHasTarget;

        // ---------------------------------------------------------------- death traces

        private void LateUpdate()
        {
            if (!body || !movement || !fighter) return;
            UpdateFinale();
            UpdateDeathCard();
            UpdateDebugShortcut();
            if (!fighter.Defeated && movement.IsGrounded && body.position.y > route.RoadSurface - 1.5f &&
                !route.IsHub(body.position.x))
            {
                lastSafeFeet = new Vector2(body.position.x, movement.FeetY);
                hasSafeFeet = true;
            }

            if (!fighter.Defeated && traces.Count > 0)
            {
                Vector2 feet = new(body.position.x, movement.FeetY);
                for (int i = traces.Count - 1; i >= 0; i--)
                {
                    var trace = traces[i];
                    if (!trace || trace.Remaining <= 0f)
                    {
                        if (trace) Destroy(trace.gameObject);
                        traces.RemoveAt(i);
                        continue;
                    }
                    if (trace.Touches(feet)) ReclaimTrace(trace, i);
                }
            }

            if (InHub && !fighter.Defeated && Time.time >= nextHubSave && !MenuBlocksGameplay)
            {
                nextHubSave = Time.time + HubSaveInterval;
                AutoSave();
            }
        }

        private Vector2 DeathSpot()
        {
            bool fell = body.position.y < route.RoadSurface - 1.5f;
            if (!fell && movement.IsGrounded) return new Vector2(body.position.x, movement.FeetY);
            return hasSafeFeet ? lastSafeFeet : new Vector2(body.position.x, route.RoadSurface);
        }

        private void DropDeathTrace(Vector2 feet, ResourceWallet lost)
        {
            if (lost == null || !lost.Entries.Any(e => e.Value > 0) || route.IsHub(feet.x)) return;
            while (traces.Count >= MaxTraces)
            {
                if (traces[0]) Destroy(traces[0].gameObject);
                traces.RemoveAt(0);
            }
            traces.Add(DeathTrace.Create(feet, lost, TraceLifetime));
            Sfx.Play("TraceDrop", feet);
        }

        private void ReclaimTrace(DeathTrace trace, int index)
        {
            var text = new StringBuilder("Потерянное возвращено");
            foreach (var item in trace.Loot.Entries)
            {
                if (item.Value <= 0) continue;
                (AtHubPosition ? bank : pocket).Add(item.Key, item.Value);
                text.Append($"  ·  +{item.Value} {item.Key.displayName}");
            }
            Sfx.Play("TracePickup", trace.transform.position);
            InkFx.Respawn(trace.transform.position, trace.transform.position);
            Destroy(trace.gameObject);
            traces.RemoveAt(index);
            Say(text.ToString());
        }

        private void ClearDeathTraces()
        {
            foreach (var t in traces) if (t) Destroy(t.gameObject);
            traces.Clear();
        }

        // ---------------------------------------------------------------- persistent save

        private void AutoSave()
        {
            if (!CanCaptureSnapshot || GameFlow.IsLoading) return;
            var snapshot = CaptureSnapshot();
            snapshot.checkpoint = Checkpoint.Hub;   // a loaded game always wakes up at the campfire
            snapshot.startFight = false;
            var save = new PersistentSave
            {
                snapshot = snapshot,
                traces = traces.Where(t => t && t.Remaining > 1f).Select(t => new TraceSave
                {
                    x = t.transform.position.x,
                    y = t.transform.position.y,
                    remaining = t.Remaining,
                    loot = t.Loot.Capture()
                }).ToArray()
            };
            SaveService.Write(save);
        }

        private DevSnapshot LoadPersistentSave()
        {
            var save = SaveService.Load();
            if (save == null) return null;
            foreach (var t in save.traces ?? System.Array.Empty<TraceSave>())
            {
                var loot = new ResourceWallet();
                loot.Restore(t.loot, resources);
                if (t.remaining > 1f) traces.Add(DeathTrace.Create(new Vector2(t.x, t.y), loot, t.remaining));
            }
            Say("Странник просыпается у костра.");
            return save.snapshot;
        }

        private void OnApplicationQuit() => AutoSave();

        // ---------------------------------------------------------------- goals

        private WeaponDefinition HarvestWeapon =>
            harvestWeapon ? harvestWeapon : harvestWeapon = System.Array.Find(stock, w => w && w.harvestResource);

        private float MerchantX
        {
            get
            {
                if (!merchantSpot)
                {
                    var stall = FindFirstObjectByType<MerchantStall>();
                    if (stall) merchantSpot = stall.transform;
                }
                return merchantSpot ? merchantSpot.position.x : hubEntry.position.x;
            }
        }

        /// The next thing to do in the level-1 loop, or null to fall back to the location hint.
        private string GoalObjective()
        {
            goalHasTarget = false;
            float x = body.position.x;
            float village = route.VillageEntrance + 3f;
            var scythe = HarvestWeapon;

            if (route.IsStartingArea(x)) return Goal("Иди к костру — там хаб", hubEntry.position.x);

            if (traces.Count > 0 && !InHub)
            {
                var nearest = traces.Where(t => t).OrderBy(t => Mathf.Abs(t.transform.position.x - x)).FirstOrDefault();
                if (nearest && Mathf.Abs(nearest.transform.position.x - x) < 40f)
                    return Goal($"Верни потерянное · след высохнет через {nearest.Remaining:0} с", nearest.transform.position.x);
            }

            if (scythe && !OwnsWeapon(scythe))
            {
                int price = scythe.price.amount;
                if (SilverBalance < price)
                    return x < village
                        ? Goal($"Добудь серебро в деревне · {SilverBalance:N0} / {price:N0} · {scythe.displayName}", village)
                        : Goal($"Убивай тварей ради серебра · {SilverBalance:N0} / {price:N0} · {scythe.displayName}", null);
                return Goal($"Серебра хватает. Торговец в хабе продаст: {scythe.displayName} (F)", MerchantX);
            }

            if (!BelfryBossDefeated)
            {
                if (belfryBlood < BelfryBloodRequired)
                {
                    if (scythe && Equipped != scythe) return Goal($"Смени оружие (E): {scythe.displayName}", null);
                    return x < village
                        ? Goal("Иди в деревню: кровь для колокола даёт только добивание косой", village)
                        : Goal($"Добивай тварей косой · кровь {belfryBlood:N0} / {BelfryBloodRequired:N0}", null);
                }
                return Goal("Колокол звонит. Иди к звоннице", route.BellX);
            }

            if (BelfryMemoryPending) return Goal("Вернись к костру: проклятие хочет говорить", CampfireX);
            if (!InHub) return Goal("Звонарь повержен. Вернись к костру — торговец ждёт", hubEntry.position.x);
            return Goal("Усиль оружие у торговца (F) · дорога дальше пока закрыта", null);
        }

        private string Goal(string text, float? targetX)
        {
            goalHasTarget = targetX.HasValue;
            if (targetX.HasValue) goalTargetX = targetX.Value;
            return text;
        }

        private void DrawGoalPointer(float width, float height)
        {
            if (!goalHasTarget || !InkReady || !inkHud.arrow || fighter.Defeated || BelfryFightActive) return;
            float dx = goalTargetX - body.position.x;
            if (Mathf.Abs(dx) < 2.5f) return;
            var cam = Camera.main;
            if (!cam) return;

            float guiScale = Screen.width / width;
            Vector3 screen = cam.WorldToScreenPoint(new Vector3(goalTargetX, body.position.y + 2.2f, 0f));
            float gx = screen.x / guiScale;
            float bob = Mathf.Sin(Time.time * 3.2f) * 6f;
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 4f);
            var previous = GUI.color;
            var matrix = GUI.matrix;
            const float w = 70f, h = 44f;

            if (gx > 40f && gx < width - 40f)
            {
                // target on screen: a brush arrow hovering above it, pointing down
                float gy = (Screen.height - screen.y) / guiScale;
                var r = new Rect(gx - w * 0.5f, gy - h * 0.5f + bob, w, h);
                GUIUtility.RotateAroundPivot(90f, r.center * guiScale);  // pivot is in screen space under a scaled GUI.matrix
                GUI.color = new Color(HudBlood.r, HudBlood.g, HudBlood.b, 0.85f * pulse);
                GUI.DrawTexture(r, inkHud.arrow, ScaleMode.StretchToFill, true);
            }
            else
            {
                // off screen: arrow on the edge it lies beyond, with the distance under it
                bool right = dx > 0f;
                float ex = right ? width - w - 22f + bob : 22f - bob;
                var r = new Rect(ex, height * 0.42f, w, h);
                if (!right) GUIUtility.RotateAroundPivot(180f, r.center * guiScale);
                GUI.color = new Color(HudInk.r, HudInk.g, HudInk.b, 0.35f);
                GUI.DrawTexture(new Rect(r.x + 2f, r.y + 3f, r.width, r.height), inkHud.arrow, ScaleMode.StretchToFill, true);
                GUI.color = new Color(HudBlood.r, HudBlood.g, HudBlood.b, 0.9f * pulse);
                GUI.DrawTexture(r, inkHud.arrow, ScaleMode.StretchToFill, true);
                GUI.matrix = matrix;
                GUI.color = previous;
                DrawHudLabel(new Rect(right ? width - 110f : 18f, height * 0.42f + h + 2f, 92f, 20f),
                    $"{Mathf.Abs(dx):0} м", true);
            }
            GUI.matrix = matrix;
            GUI.color = previous;
        }
    }
}
