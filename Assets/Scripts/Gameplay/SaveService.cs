using System;
using System.IO;
using UnityEngine;

namespace TCT.Gameplay
{
    [Serializable]
    internal sealed class PersistentSave
    {
        public const int CurrentVersion = 1;
        public int version;
        public string savedAt;
        public DevSnapshot snapshot;
        public TraceSave[] traces;
    }

    [Serializable]
    internal struct TraceSave
    {
        public float x, y, remaining;
        public ResourceSave[] loot;
    }

    /// The player's single persistent save (autosaved at the hub, after the boss, on quit).
    internal static class SaveService
    {
        private const string FileName = "cursewalker_save.json";
        private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static bool Exists => File.Exists(FilePath) && Load() != null;

        public static PersistentSave Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                var save = JsonUtility.FromJson<PersistentSave>(File.ReadAllText(FilePath));
                if (save?.snapshot?.game == null || save.version != PersistentSave.CurrentVersion ||
                    save.snapshot.game.version != GameSaveData.CurrentVersion) return null;
                return save;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning($"Save could not be read: {ex.Message}");
                return null;
            }
        }

        public static bool Write(PersistentSave save)
        {
            try
            {
                save.version = PersistentSave.CurrentVersion;
                save.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                Directory.CreateDirectory(Application.persistentDataPath);
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(save, true));
                if (File.Exists(FilePath)) File.Replace(temp, FilePath, FilePath + ".bak");
                else File.Move(temp, FilePath);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Save could not be written: {ex.Message}");
                return false;
            }
        }

        public static void Delete()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Save could not be deleted: {ex.Message}");
            }
        }
    }
}
