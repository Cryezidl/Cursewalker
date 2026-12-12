using System;
using UnityEngine;

namespace TCT.Gameplay
{
    [Serializable]
    internal sealed class GameSaveData
    {
        public const int CurrentVersion = 1;
        public int version;
        public string title;
        public ResourceSave[] wallet;
        public WeaponSave[] weapons;
        public string equipped;
        public DemonNodeSave[] demonNodes;
        public int belfryBlood;
        public bool belfryDefeated;
        public string[] viewedMemories;
    }

    [Serializable]
    internal struct ResourceSave
    {
        public string resource;
        public int amount;
    }

    [Serializable]
    internal struct WeaponSave
    {
        public string weapon;
        public int[] levels;
    }

    [Serializable]
    internal struct DemonNodeSave
    {
        public string demon;
        public string node;
    }

    // Route markers keep built-in presets usable when the scene layout changes.
    internal enum Checkpoint { Hub, Village, BelfryEntrance, BelfryArena, RoutePosition }

    [Serializable]
    internal sealed class DevSnapshot
    {
        public GameSaveData game;
        public Checkpoint checkpoint;
        public float routeX;
        public bool startFight;
        public ResourceSave[] pocket;
    }
}

