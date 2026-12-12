using UnityEngine;
using UnityEngine.Localization.Settings;

namespace TCT.Gameplay
{
    internal static class GameSettings
    {
        private const string Prefix = "Cursewalker.Settings.";
        private const string ModeKey = Prefix + "DisplayMode";
        private const string WidthKey = Prefix + "Width";
        private const string HeightKey = Prefix + "Height";
        private const string VSyncKey = Prefix + "VSync";

        public static float Effects { get; private set; }
        public static float Shake { get; private set; }
        public static float Master => ReadAmount("Master");
        public static float Music => ReadAmount("Music");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            AudioListener.volume = Master;
            Effects = ReadAmount("Effects");
            Shake = ReadAmount("Shake");
            if (PlayerPrefs.HasKey(VSyncKey)) QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncKey);
            if (PlayerPrefs.HasKey(ModeKey))
                Screen.SetResolution(PlayerPrefs.GetInt(WidthKey, Screen.width),
                    PlayerPrefs.GetInt(HeightKey, Screen.height), DisplayMode);

            string language = PlayerPrefs.GetString(Prefix + "Language", "ru");   // the game is written in Russian first
            if (language.Length > 0) LocalizationSettings.InitializationOperation.Completed += _ => ApplyLanguage(language);
        }

        public static FullScreenMode DisplayMode =>
            (FullScreenMode)PlayerPrefs.GetInt(ModeKey, (int)Screen.fullScreenMode);

        public static Vector2Int DisplaySize => new(
            PlayerPrefs.GetInt(WidthKey, Screen.width), PlayerPrefs.GetInt(HeightKey, Screen.height));

        public static void SetDisplay(Vector2Int size, FullScreenMode mode)
        {
            Screen.SetResolution(size.x, size.y, mode);
            PlayerPrefs.SetInt(WidthKey, size.x);
            PlayerPrefs.SetInt(HeightKey, size.y);
            PlayerPrefs.SetInt(ModeKey, (int)mode);
            PlayerPrefs.Save();
        }

        public static void SetVSync(bool enabled)
        {
            QualitySettings.vSyncCount = enabled ? 1 : 0;
            PlayerPrefs.SetInt(VSyncKey, QualitySettings.vSyncCount);
            PlayerPrefs.Save();
        }

        public static void SetLanguage(string code)
        {
            ApplyLanguage(code);
            PlayerPrefs.SetString(Prefix + "Language", code);
            PlayerPrefs.Save();
        }

        private static void ApplyLanguage(string code)
        {
            var locale = LocalizationSettings.AvailableLocales.GetLocale(code);
            if (locale != null) LocalizationSettings.SelectedLocale = locale;
        }

        public static void SetMaster(float value) => AudioListener.volume = StoreAmount("Master", value);
        public static void SetMusic(float value) => StoreAmount("Music", value);
        public static void SetEffects(float value) => Effects = StoreAmount("Effects", value);
        public static void SetShake(float value) => Shake = StoreAmount("Shake", value);

        private static float ReadAmount(string key) => Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + key, 1f));

        private static float StoreAmount(string key, float value)
        {
            value = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(Prefix + key, value);
            PlayerPrefs.Save();
            return value;
        }
    }
}

