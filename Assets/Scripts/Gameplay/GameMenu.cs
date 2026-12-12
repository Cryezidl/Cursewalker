using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace TCT.Gameplay
{
    [DefaultExecutionOrder(-90)]
    public sealed class GameMenu : MonoBehaviour
    {
        private enum Page { Home, Settings, Confirm, Development }

        private static readonly Color Ink = new(0.034f, 0.028f, 0.060f);
        private static readonly Color Gold = new(0.88f, 0.72f, 0.48f);
        private static readonly Color TextColor = new(0.94f, 0.90f, 0.98f);
        private readonly LocalizedStringTable strings = new() { TableReference = "UI" };
        private StringTable table;
        private DemoExpedition expedition;
        private GUIStyle title, label, button, slider, thumb, toggle;
        private Page page;
        private bool paused;
        private float timeBeforePause;
        private int resumedFrame = -1;
        private Action confirmAction;
        private string confirmKey;
        private Vector2 settingsScroll;
        private Vector2Int[] resolutions;
        private DevSaveService.Entry[] customPresets = Array.Empty<DevSaveService.Entry>();
        private Vector2 presetScroll;
        private string presetName = "";
        private string statusKey;
        private float statusUntil;

        internal bool BlocksGameplay => paused || resumedFrame == Time.frameCount;
        private bool IsTitle => !expedition;
        private bool? saveExists;
        internal void Bind(DemoExpedition owner) => expedition = owner;

        private void OnEnable() => strings.TableChanged += SetTable;
        private void SetTable(StringTable value) => table = value;
        internal string Text(string key) => table?.GetEntry(key)?.LocalizedValue ?? "…";

        private void OnDisable()
        {
            strings.TableChanged -= SetTable;
            Resume();
        }

        private void Update()
        {
            if (GameFlow.IsLoading || (expedition && expedition.MemoryBlocksGameplay)) return;
            var keys = Keyboard.current;
            if (keys == null) return;

            if (Debug.isDebugBuild && HandleDebugKeys(keys)) return;

            if (!keys.escapeKey.wasPressedThisFrame) return;
            if (page != Page.Home) Back();
            else if (paused) Resume();
            else if (expedition && expedition.CanPause) Pause();
        }

        private void Pause()
        {
            expedition.EndHitstop();
            paused = true;
            timeBeforePause = Time.timeScale;
            Time.timeScale = 0f;
        }

        private void Resume()
        {
            if (!paused) return;
            paused = false;
            page = Page.Home;
            resumedFrame = Time.frameCount;
            Time.timeScale = timeBeforePause;
        }

        private void Back()
        {
            page = Page.Home;
            confirmAction = null;
            GUIUtility.keyboardControl = 0;
        }

        private void OnGUI()
        {
            if (GameFlow.IsLoading || (expedition && expedition.MemoryBlocksGameplay)) return;
            if (!IsTitle && !paused)
            {
                if (Time.unscaledTime < statusUntil)
                    GUI.Box(new Rect(Screen.width / 2f - 220, 14, 440, 32), Text(statusKey));
                return;
            }

            SetStyles();
            GUI.depth = -100;
            var ink = InkUiSkin.Get();
            bool inked = ink && ink.Ready;
            if (inked) ink.DrawBackdrop(new Rect(0, 0, Screen.width, Screen.height), IsTitle);
            else Fill(new Rect(0, 0, Screen.width, Screen.height), IsTitle ? Ink : new Color(0.015f, 0.012f, 0.026f, 0.80f));

            const float panelWidth = 640f, panelHeight = 610f, margin = 30f;
            float scale = Mathf.Min(1.25f, Screen.width / (panelWidth + 32), Screen.height / (panelHeight + 32));
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - panelWidth * scale) / 2f,
                (Screen.height - panelHeight * scale) / 2f), Quaternion.identity, new Vector3(scale, scale, 1f));
            try
            {
                if (inked)
                {
                    ink.DrawPanel(new Rect(0, 0, panelWidth, panelHeight));
                    ink.DrawRule(new Rect(margin + 34f, 100f, 300f, 12f), Color.white);
                }
                else
                {
                    Fill(new Rect(0, 0, panelWidth, panelHeight), new Color(0.063f, 0.047f, 0.100f));
                    Fill(new Rect(0, 0, panelWidth, 2), Gold);
                }
                if (inked) GUILayout.BeginArea(new Rect(margin + 36, 44, panelWidth - margin * 2 - 72, panelHeight - 84));
                else GUILayout.BeginArea(new Rect(margin, 20, panelWidth - margin * 2, panelHeight - 38));
                GUILayout.Label(Text(IsTitle ? "menu.title" : "menu.pause"), title);
                switch (page)
                {
                    case Page.Home: DrawHome(); break;
                    case Page.Settings: DrawSettings(); break;
                    case Page.Confirm: DrawConfirmation(); break;
                    case Page.Development: DrawDevelopment(); break;
                }
                if (!string.IsNullOrEmpty(statusKey) && Time.unscaledTime < statusUntil)
                    GUILayout.Label(Text(statusKey), label);
                GUILayout.EndArea();
            }
            finally
            {
                GUI.matrix = previous;
            }
        }

        private void DrawHome()
        {
            if (IsTitle)
            {
                if (saveExists ??= SaveService.Exists)
                {
                    string caption = Text("menu.continue");
                    if (DrawButton(caption == "…" ? "Продолжить" : caption, true)) GameFlow.StartGame();
                }
                if (Button("menu.new"))
                {
                    SaveService.Delete();
                    GameFlow.StartGame();
                }
            }
            else if (Button("menu.resume")) Resume();

            if (Debug.isDebugBuild)
            {
                GUILayout.Space(14);
                GUILayout.Label(Text("debug.title"), label);
                if (Button("preset.before-boss")) StartPreset("before-boss");
                if (Button("preset.after-boss")) StartPreset("after-boss");
                if (Button("debug.all")) OpenDevelopment();
                GUILayout.Space(14);
            }
            if (Button("settings.title"))
            {
                page = Page.Settings;
                settingsScroll = Vector2.zero;
                resolutions = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height))
                    .Append(GameSettings.DisplaySize).Distinct().OrderBy(r => r.x).ThenBy(r => r.y).ToArray();
            }
            if (!IsTitle && Button("menu.main")) Confirm("menu.confirmMain", GameFlow.ReturnToMenu);
            if (Button("menu.quit")) Confirm("menu.confirmQuit", Quit);
        }

        private void Confirm(string key, Action action)
        {
            page = Page.Confirm;
            confirmKey = key;
            confirmAction = action;
        }

        private void DrawConfirmation()
        {
            GUILayout.Label(Text(confirmKey), label);
            if (!IsTitle)
                GUILayout.Label(Text(expedition.InHub ? "menu.loseSession" : "menu.loseRun"), label);
            if (Button("menu.confirm")) confirmAction?.Invoke();
            if (Button("menu.back")) Back();
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void DrawSettings()
        {
            GUILayout.Label(Text("settings.title"), label);
            settingsScroll = GUILayout.BeginScrollView(settingsScroll, GUILayout.Height(410));
            GUILayout.Label(Text("settings.audio"), label);
            Slider("settings.master", GameSettings.Master, GameSettings.SetMaster);
            Slider("settings.music", GameSettings.Music, GameSettings.SetMusic);
            Slider("settings.effects", GameSettings.Effects, GameSettings.SetEffects);

            GUILayout.Label(Text("settings.display"), label);
            string modeKey = GameSettings.DisplayMode switch
            {
                FullScreenMode.Windowed => "settings.window",
                FullScreenMode.ExclusiveFullScreen => "settings.fullscreen",
                _ => "settings.borderless"
            };
            if (ValueButton("settings.mode", Text(modeKey)))
            {
                var next = GameSettings.DisplayMode switch
                {
                    FullScreenMode.Windowed => FullScreenMode.FullScreenWindow,
                    FullScreenMode.ExclusiveFullScreen => FullScreenMode.Windowed,
                    _ => FullScreenMode.ExclusiveFullScreen
                };
                GameSettings.SetDisplay(GameSettings.DisplaySize, next);
            }

            var size = GameSettings.DisplaySize;
            if (ValueButton("settings.resolution", $"{size.x} × {size.y}"))
            {
                int next = (Array.IndexOf(resolutions, size) + 1) % resolutions.Length;
                GameSettings.SetDisplay(resolutions[next], GameSettings.DisplayMode);
            }

            bool vsync = QualitySettings.vSyncCount != 0;
            bool nextVSync = toggle != null ? GUILayout.Toggle(vsync, Text("settings.vsync"), toggle)
                : GUILayout.Toggle(vsync, Text("settings.vsync"));
            if (vsync != nextVSync) GameSettings.SetVSync(nextVSync);

            GUILayout.Label(Text("settings.gameplay"), label);
            string language = table?.LocaleIdentifier.Code;
            if (ValueButton("settings.language", language == "ru" ? "Русский" : "English") && table != null)
                GameSettings.SetLanguage(LocalizationSettings.SelectedLocale?.Identifier.Code == "ru" ? "en" : "ru");
            Slider("settings.shake", GameSettings.Shake, GameSettings.SetShake);

            GUILayout.Label(Text("settings.controls"), label);
            GUILayout.Label(Text("settings.bindings"), label);
            GUILayout.EndScrollView();
            if (Button("menu.back")) Back();
        }

        private void Slider(string key, float value, Action<float> changed)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Text(key), label, GUILayout.Width(215));
            float next = slider != null
                ? GUILayout.HorizontalSlider(value, 0f, 1f, slider, thumb)
                : GUILayout.HorizontalSlider(value, 0f, 1f);
            GUILayout.Label($"{next:P0}", label, GUILayout.Width(48));
            GUILayout.EndHorizontal();
            if (!Mathf.Approximately(value, next)) changed(next);
        }

        private bool ValueButton(string key, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Text(key), label, GUILayout.Width(215));
            bool click = GUILayout.Button(value, button, GUILayout.Height(30));
            GUILayout.EndHorizontal();
            return click;
        }

        private bool HandleDebugKeys(Keyboard keys)
        {
            if (keys.f9Key.wasPressedThisFrame)
            {
                LoadPreset(DevSaveService.LoadQuick(), "debug.noQuickSave");
                return true;
            }
            if (!keys.f5Key.wasPressedThisFrame || !expedition || !expedition.CanCaptureSnapshot) return false;
            bool saved = DevSaveService.SaveQuick(expedition.CaptureSnapshot());
            ShowStatus(saved ? "debug.quickSaved" : "debug.writeError");
            return true;
        }

        private void OpenDevelopment()
        {
            page = Page.Development;
            customPresets = DevSaveService.List();
            presetScroll = Vector2.zero;
        }

        private void DrawDevelopment()
        {
            GUILayout.Label(Text("debug.title"), label);
            GUILayout.Label(Text("debug.hotkeys"), label);
            presetScroll = GUILayout.BeginScrollView(presetScroll, GUILayout.Height(IsTitle ? 390 : 314));
            if (Button("preset.clean")) StartPreset("clean");
            if (Button("preset.village")) StartPreset("village");
            if (Button("preset.before-boss")) StartPreset("before-boss");
            if (Button("preset.after-boss")) StartPreset("after-boss");
            Button("preset.zone2", enabled: false);
            if (Button("preset.max-weapons")) StartPreset("max-weapons");
            foreach (var preset in customPresets)
            {
                string caption = preset.Snapshot != null
                    ? preset.Name : $"{preset.Name} · {Text("debug.invalidPreset")}";
                if (DrawButton(caption, preset.Snapshot != null))
                    LoadPreset(preset.Snapshot, "debug.invalidPreset");
            }
            GUILayout.EndScrollView();

            if (!IsTitle)
            {
                GUILayout.Label(Text("debug.presetName"), label);
                presetName = GUILayout.TextField(presetName, 64, GUILayout.Height(25));
                bool canSave = !string.IsNullOrWhiteSpace(presetName) && expedition.CanCaptureSnapshot;
                if (Button("debug.saveNamed", canSave))
                {
                    bool saved = DevSaveService.SaveNamed(presetName, expedition.CaptureSnapshot());
                    if (saved)
                    {
                        presetName = "";
                        GUIUtility.keyboardControl = 0;
                        customPresets = DevSaveService.List();
                    }
                    ShowStatus(saved ? "debug.namedSaved" : "debug.writeError");
                }
            }
            if (Button("menu.back")) Back();
        }

        private void StartPreset(string id) => LoadPreset(DevSaveService.LoadBuiltIn(id), "debug.invalidPreset");

        private void LoadPreset(DevSnapshot snapshot, string error)
        {
            if (snapshot != null) GameFlow.StartGame(snapshot);
            else ShowStatus(error);
        }

        private void ShowStatus(string key)
        {
            statusKey = key;
            statusUntil = Time.unscaledTime + 4f;
        }

        private bool Button(string key, bool enabled = true) => DrawButton(Text(key), enabled);

        private bool DrawButton(string caption, bool enabled)
        {
            bool previous = GUI.enabled;
            GUI.enabled = previous && enabled;
            bool clicked = GUILayout.Button(caption, button, GUILayout.Height(slider != null ? 46 : 37));
            GUI.enabled = previous;
            return clicked;
        }

        private void SetStyles()
        {
            if (title != null) return;
            var ink = InkUiSkin.Get();
            if (ink && ink.Ready)
            {
                title = new GUIStyle(GUI.skin.label)
                {
                    font = ink.serifBold, fontSize = 38, fixedHeight = 62,
                    alignment = TextAnchor.MiddleLeft, normal = { textColor = InkUiSkin.Blood }
                };
                label = new GUIStyle(GUI.skin.label)
                {
                    font = ink.serif, fontSize = 17, wordWrap = true, normal = { textColor = InkUiSkin.Ink }
                };
                button = ink.ButtonStyle(18);
                button.margin = new RectOffset(0, 0, 3, 3);
                slider = new GUIStyle(GUI.skin.horizontalSlider)
                {
                    fixedHeight = 12, border = new RectOffset(8, 8, 0, 0), margin = new RectOffset(4, 4, 12, 4),
                    normal = { background = ink.underline }
                };
                thumb = new GUIStyle(GUI.skin.horizontalSliderThumb)
                {
                    fixedWidth = 20, fixedHeight = 20,
                    normal = { background = ink.blot }, hover = { background = ink.blot }, active = { background = ink.blot }
                };
                toggle = new GUIStyle(GUI.skin.toggle) { font = ink.serif, fontSize = 17 };
                toggle.normal.textColor = toggle.onNormal.textColor = InkUiSkin.Ink;
                toggle.hover.textColor = toggle.onHover.textColor = InkUiSkin.Blood;
                return;
            }
            title = new GUIStyle(GUI.skin.label)
            {
                fontSize = 35, fontStyle = FontStyle.Bold, fixedHeight = 62,
                alignment = TextAnchor.MiddleLeft, normal = { textColor = Gold }
            };
            label = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16, wordWrap = true, normal = { textColor = TextColor }
            };
            button = new GUIStyle(GUI.skin.button)
            {
                fontSize = 16, normal = { textColor = TextColor }, hover = { textColor = Gold }
            };
        }

        private static void Fill(Rect area, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}

