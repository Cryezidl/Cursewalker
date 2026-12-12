using UnityEngine;

namespace TCT.Gameplay
{
    /// <summary>
    /// Watches the hero and, when they come back from defeat at the campfire, raises an ink
    /// column over them and throws a burst of embers out of the fire.
    /// </summary>
    public sealed class CampfireRespawnFx : MonoBehaviour
    {
        [SerializeField] private ArenaFighter hero;
        [SerializeField] private Transform fire;

        private bool wasDefeated;

        private void Awake()
        {
            if (!hero) hero = FindAnyObjectByType<ArenaFighter>();
            if (!fire) fire = transform;
        }

        private void Update()
        {
            if (!hero) return;
            bool defeated = hero.Defeated;
            if (wasDefeated && !defeated)
            {
                InkFx.Respawn((Vector2)hero.transform.position + Vector2.down * 0.5f, fire.position);
                Sfx.Play("Respawn", fire.position);
            }
            wasDefeated = defeated;
        }
    }
}
