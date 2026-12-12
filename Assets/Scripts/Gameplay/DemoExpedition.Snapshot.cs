using System;
using System.Linq;
using UnityEngine;

namespace TCT.Gameplay
{
    public sealed partial class DemoExpedition
    {
        internal DevSnapshot CaptureSnapshot() => new()
        {
            game = new GameSaveData
            {
                version = GameSaveData.CurrentVersion,
                wallet = bank.Capture(),
                weapons = owned.Select(weapon => new WeaponSave
                {
                    weapon = weapon.name,
                    levels = ProgressFor(weapon).CaptureLevels()
                }).ToArray(),
                equipped = Equipped.name,
                demonNodes = Demons.Capture(),
                belfryBlood = belfryBlood,
                belfryDefeated = BelfryBossDefeated,
                viewedMemories = viewedMemories.ToArray()
            },
            checkpoint = InHub ? Checkpoint.Hub : Checkpoint.RoutePosition,
            routeX = body.position.x,
            startFight = BelfryFightActive,
            pocket = pocket.Capture()
        };

        private void RestoreSnapshot(DevSnapshot snapshot)
        {
            GameSaveData save = snapshot.game;
            bank.Restore(save.wallet, resources);
            pocket.Restore(snapshot.pocket, resources);
            foreach (var progress in save.weapons ?? Array.Empty<WeaponSave>())
            {
                var weapon = progress.weapon == starter.name
                    ? starter : Array.Find(stock, candidate => candidate && candidate.name == progress.weapon);
                if (!weapon) continue;
                if (!OwnsWeapon(weapon)) AddWeapon(weapon);
                ProgressFor(weapon).RestoreLevels(weapon, progress.levels);
            }

            var equipped = owned.Find(weapon => weapon.name == save.equipped);
            Equip(equipped ? equipped : starter);
            belfryBlood = Mathf.Clamp(save.belfryBlood, 0, BelfryBloodRequired);
            BelfryBossDefeated = save.belfryDefeated;
            viewedMemories.UnionWith(save.viewedMemories ?? Array.Empty<string>());
            GrantBaseArteries();
            foreach (var node in save.demonNodes ?? Array.Empty<DemonNodeSave>())
            {
                var demon = belfryCurse && belfryCurse.name == node.demon
                    ? belfryCurse : menu ? menu.FindDemon(node.demon) : null;
                if (demon && demon.FindUpgrade(node.node) != null) Demons.RestoreNode(demon, node.node);
            }

            Vector2 spawn = snapshot.checkpoint == Checkpoint.Hub
                ? hubEntry.position : CheckpointPosition(snapshot);
            fighter.BeginEncounter(spawn);
            InHub = route.IsHub(spawn.x);
            if (InHub) pocket.DepositInto(bank);
            if (snapshot.startFight) UpdateBelfryFight(true);
        }

        private Vector2 CheckpointPosition(DevSnapshot snapshot)
        {
            float x = snapshot.checkpoint switch
            {
                Checkpoint.Village => route.VillageEntrance + 2f,
                Checkpoint.BelfryEntrance => route.VillageEnd - 0.6f,
                Checkpoint.BelfryArena => route.VillageEnd + 4f,
                _ => snapshot.routeX
            };
            x = Mathf.Clamp(x, route.EncounterStart + 0.5f, route.EncounterEnd - 0.5f);
            var ground = Physics2D.Raycast(new Vector2(x, route.RoadSurface + 8f),
                Vector2.down, 12f, LayerMask.GetMask("Ground"));
            float floor = ground.collider ? ground.point.y : route.RoadSurface;
            float feetOffset = transform.position.y - movement.FeetY;
            return new Vector2(x, floor + feetOffset + 0.05f);
        }
    }
}

