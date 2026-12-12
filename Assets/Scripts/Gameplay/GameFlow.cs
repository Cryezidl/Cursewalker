using UnityEngine;
using UnityEngine.SceneManagement;

namespace TCT.Gameplay
{
    internal static class GameFlow
    {
        public const string MainMenu = "MainMenu";
        private const string GameScene = "CombatDemo";
        private static DevSnapshot nextSnapshot;
        public static bool IsLoading { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            nextSnapshot = null;
            IsLoading = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        public static void StartGame(DevSnapshot snapshot = null) => Load(GameScene, snapshot);
        public static void ReturnToMenu() => Load(MainMenu, null);

        private static void Load(string scene, DevSnapshot snapshot)
        {
            if (IsLoading) return;
            nextSnapshot = snapshot;
            IsLoading = true;
            SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!IsLoading) return;
            IsLoading = false;
            Time.timeScale = 1f;
        }

        public static DevSnapshot TakeSnapshot()
        {
            var snapshot = nextSnapshot;
            nextSnapshot = null;
            return snapshot;
        }
    }
}

