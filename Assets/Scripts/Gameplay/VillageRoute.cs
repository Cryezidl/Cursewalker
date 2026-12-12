using UnityEngine;

namespace TCT.Gameplay
{
    public sealed class VillageRoute : MonoBehaviour
    {
        [SerializeField] private Transform hubStart, hubBoundary;
        [SerializeField] private Transform villageGate;
        [SerializeField] private Transform well;
        [SerializeField] private Transform belfry, bell;
        [SerializeField] private Transform exitRoad;
        [SerializeField] private BoxCollider2D playableRoad;

        public bool IsStartingArea(float x) => x < hubStart.position.x;
        public bool IsHub(float x) => x >= hubStart.position.x && x < hubBoundary.position.x;
        public float HubEnd => hubBoundary.position.x;
        public bool IsRoad(float x) => x >= hubBoundary.position.x && x < VillageEntrance;
        public float VillageEntrance => villageGate.position.x;
        public float VillageEnd => belfry.position.x;
        public bool IsVillage(float x) => x >= VillageEntrance && x < VillageEnd;
        internal float EncounterStart => playableRoad ? playableRoad.bounds.min.x : hubStart.position.x;
        internal float EncounterEnd => playableRoad ? playableRoad.bounds.max.x : exitRoad.position.x;
        internal float RoadSurface => playableRoad ? playableRoad.bounds.max.y : belfry.position.y;
        internal float BellX => bell ? bell.position.x : belfry.position.x;
        public bool IsBossArena(float x) => x >= VillageEnd && x < exitRoad.position.x;

        public string AreaName(float x)
        {
            if (IsStartingArea(x)) return "Стартовая локация";
            if (IsHub(x)) return "Хаб";
            if (IsRoad(x)) return "Дорога к деревне";
            if (IsVillage(x)) return x < well.position.x ? "Пепельная деревня" : "Площадь у колодца";
            if (IsBossArena(x)) return "Арена босса у звонницы";
            return "Дорога в следующие уровни";
        }
    }
}
