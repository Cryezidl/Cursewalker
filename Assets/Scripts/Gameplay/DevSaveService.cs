using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TCT.Gameplay
{
    internal static class DevSaveService
    {
        public readonly struct Entry
        {
            public readonly string Name;
            public readonly DevSnapshot Snapshot;

            public Entry(string name, DevSnapshot snapshot)
            {
                Name = name;
                Snapshot = snapshot;
            }
        }

        private const string QuickSaveFile = "quicksave.json";

        private static string DirectoryPath =>
#if UNITY_EDITOR
            Path.Combine(Application.dataPath, "Data", "DevSaves");
#else
            Path.Combine(Application.persistentDataPath, "DevSaves");
#endif

        private static string BuiltInPath =>
#if UNITY_EDITOR
            Path.Combine(DirectoryPath, "BuiltIn");
#else
            Path.Combine(Application.streamingAssetsPath, "DevSaves");
#endif

        public static DevSnapshot CleanStart() => LoadBuiltIn("clean");

        public static DevSnapshot LoadBuiltIn(string key) =>
            Read(Path.Combine(BuiltInPath, key + ".json")).Snapshot;

        public static Entry[] List()
        {
            try
            {
                return Directory.Exists(DirectoryPath)
                    ? Directory.EnumerateFiles(DirectoryPath, "*.json")
                        .Where(path => !string.Equals(Path.GetFileName(path), QuickSaveFile, StringComparison.OrdinalIgnoreCase))
                        .Select(Read).OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
                        .ToArray()
                    : Array.Empty<Entry>();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Array.Empty<Entry>();
            }
        }

        public static DevSnapshot LoadQuick() => Read(Path.Combine(DirectoryPath, QuickSaveFile)).Snapshot;
        public static bool SaveQuick(DevSnapshot snapshot) => Write(QuickSaveFile, snapshot, overwrite: true);

        public static bool SaveNamed(string title, DevSnapshot snapshot)
        {
            title = title.Trim();
            if (title.Length == 0) return false;
            snapshot.game.title = title;
            // Unique filenames keep repeated preset names from overwriting the earlier moment.
            return Write(Guid.NewGuid().ToString("N") + ".json", snapshot, overwrite: false);
        }

        private static Entry Read(string path)
        {
            string filename = Path.GetFileNameWithoutExtension(path);
            try
            {
                if (!File.Exists(path)) return new Entry(filename, null);
                var snapshot = JsonUtility.FromJson<DevSnapshot>(File.ReadAllText(path));
                if (snapshot?.game == null || snapshot.game.version != GameSaveData.CurrentVersion ||
                    !Enum.IsDefined(typeof(Checkpoint), snapshot.checkpoint) || !float.IsFinite(snapshot.routeX))
                    return new Entry(filename, null);
                return new Entry(string.IsNullOrWhiteSpace(snapshot.game.title) ? filename : snapshot.game.title, snapshot);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return new Entry(filename, null);
            }
        }

        private static bool Write(string filename, DevSnapshot snapshot, bool overwrite)
        {
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                string path = Path.Combine(DirectoryPath, filename);
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temp, JsonUtility.ToJson(snapshot, true));
                    if (overwrite && File.Exists(path)) File.Replace(temp, path, path + ".bak");
                    else File.Move(temp, path);
                }
                finally
                {
                    File.Delete(temp);
                }
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
