using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TCT.Gameplay
{
    public sealed partial class DemoExpedition
    {
        private const float CampfireMemoryRadius = 1.6f;
        private const float MemoryZoomScale = 0.88f;
        private const float MemoryBlackAt = 2.4f;
        private const float MemoryTextAt = 2.6f;
        private const float MemoryContinueAt = 4f;
        private const float MemoryReturnFadeAt = 0.35f;
        private const float MemoryReturnEnd = 1.45f;

        [SerializeField] private Transform memoryCampfire;

        private readonly HashSet<string> viewedMemories = new();
        private MemoryDefinition activeMemory;
        private float timeBeforeMemory, memoryStartedAt, memoryReturningAt = -1f;
        private bool memoryWorldPaused;
        private CinemachineCamera memoryCamera;
        private CinemachinePositionComposer memoryComposer;
        private float memoryCameraSize;
        private Vector3 memoryCameraOffset;
        private int memoryClosedFrame = -1;
        private GUIStyle memoryTitle, memoryText, memoryButton;

        internal bool MemoryBlocksGameplay => activeMemory || memoryClosedFrame == Time.frameCount;
        private bool MemoryReturning => memoryReturningAt >= 0f;
        private float MemoryElapsed => Time.unscaledTime - memoryStartedAt;
        private bool CanContinueMemory => !MemoryReturning && MemoryElapsed >= MemoryContinueAt;

        private void TryShowHubMemory()
        {
            var curse = UnlockedBelfryCurse;
            if (!curse) return;
            var memory = curse.unlockMemory;
            if (!memory || string.IsNullOrWhiteSpace(memory.id) || viewedMemories.Contains(memory.id)) return;

            var campfire = memoryCampfire ? memoryCampfire : hubEntry;
            if (!movement.IsGrounded || Mathf.Abs(body.position.x - campfire.position.x) > CampfireMemoryRadius) return;

            EndHitstop();
            fighter.HoldForCinematic();
            timeBeforeMemory = Time.timeScale;
            activeMemory = memory;
            memoryStartedAt = Time.unscaledTime;

            memoryCamera = FindAnyObjectByType<CinemachineCamera>();
            if (!memoryCamera) return;
            memoryCameraSize = memoryCamera.Lens.OrthographicSize;
            if (memoryCamera.TryGetComponent(out memoryComposer))
                memoryCameraOffset = memoryComposer.TargetOffset;
        }

        private void UpdateMemory()
        {
            if (MemoryReturning)
            {
                float elapsed = Time.unscaledTime - memoryReturningAt;
                SetMemoryFraming(1f - MemoryEase(elapsed, MemoryReturnFadeAt, MemoryReturnEnd));
                if (elapsed >= MemoryReturnEnd) CloseMemory();
                return;
            }

            float age = MemoryElapsed;
            if (!memoryWorldPaused)
            {
                SetMemoryFraming(MemoryEase(age, 0f, MemoryBlackAt));
                if (age >= MemoryBlackAt)
                {
                    memoryWorldPaused = true;
                    Time.timeScale = 0f;
                }
            }

            var keys = Keyboard.current;
            if (CanContinueMemory && keys != null &&
                (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
                CompleteMemory();
        }

        private void CompleteMemory()
        {
            viewedMemories.Add(activeMemory.id);
            memoryReturningAt = Time.unscaledTime;
            Time.timeScale = timeBeforeMemory;
        }

        private void CloseMemory()
        {
            if (!activeMemory) return;
            SetMemoryFraming(0f);
            if (memoryCamera && memoryCamera.TryGetComponent(out CinemachineConfiner2D confiner))
                confiner.InvalidateLensCache();
            memoryCamera = null;
            memoryComposer = null;
            if (movement) movement.SetLocomotionBlocked(false);
            activeMemory = null;
            memoryReturningAt = -1f;
            memoryWorldPaused = false;
            memoryClosedFrame = Time.frameCount;
            Time.timeScale = timeBeforeMemory;
        }

        private void SetMemoryFraming(float progress)
        {
            if (!memoryCamera) return;
            memoryCamera.Lens.OrthographicSize = Mathf.Lerp(memoryCameraSize, memoryCameraSize * MemoryZoomScale, progress);
            if (memoryComposer) memoryComposer.TargetOffset = memoryCameraOffset + Vector3.down * (0.48f * progress);
        }

        private static float MemoryEase(float time, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        private void DrawMemory()
        {
            var memory = activeMemory;
            float elapsed = MemoryReturning ? Time.unscaledTime - memoryReturningAt : MemoryElapsed;
            float backgroundAlpha = MemoryReturning
                ? 1f - MemoryEase(elapsed, MemoryReturnFadeAt, MemoryReturnEnd)
                : MemoryEase(elapsed, 0.65f, MemoryBlackAt);
            float textAlpha = MemoryReturning
                ? 1f - MemoryEase(elapsed, 0f, MemoryReturnFadeAt)
                : MemoryEase(elapsed, MemoryTextAt, 3.7f);
            float buttonAlpha = MemoryReturning ? textAlpha : MemoryEase(elapsed, 3.55f, MemoryContinueAt);

            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            bool oldEnabled = GUI.enabled;
            int oldDepth = GUI.depth;
            GUI.depth = -200;
            try
            {
                DrawHudBox(new Rect(0, 0, Screen.width, Screen.height), new Color(0.019f, 0.016f, 0.027f, backgroundAlpha));
                if (textAlpha <= 0f) return;

                const float width = 760f, height = 600f;
                float scale = Mathf.Min(Screen.width / (width + 32f), Screen.height / (height + 32f), 1.5f);
                GUI.matrix = Matrix4x4.TRS(
                    new Vector3((Screen.width - width * scale) / 2f, (Screen.height - height * scale) / 2f),
                    Quaternion.identity, new Vector3(scale, scale, 1f));

                memoryTitle ??= new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter, fontSize = 34, fontStyle = FontStyle.Bold,
                    wordWrap = true, normal = { textColor = new Color(0.88f, 0.72f, 0.48f) }
                };
                memoryText ??= new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter, fontSize = 22, wordWrap = true,
                    normal = { textColor = new Color(0.94f, 0.90f, 0.98f) }
                };
                memoryButton ??= new GUIStyle(GUI.skin.button) { fontSize = 17 };

                GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, oldColor.a * textAlpha);
                bool hasArt = memory.artwork;
                GUI.Label(new Rect(40, hasArt ? 18 : 210, 680, 70), gameMenu.Text(memory.id + ".title"), memoryTitle);
                if (hasArt)
                    GUI.DrawTexture(new Rect(40, 100, 680, 304), memory.artwork, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(40, hasArt ? 420 : 290, 680, 96), gameMenu.Text(memory.id + ".text"), memoryText);

                GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, oldColor.a * buttonAlpha);
                GUI.enabled = oldEnabled && CanContinueMemory;
                if (GUI.Button(new Rect(270, 538, 220, 42), gameMenu.Text("menu.resume"), memoryButton))
                    CompleteMemory();
            }
            finally
            {
                GUI.matrix = oldMatrix;
                GUI.color = oldColor;
                GUI.enabled = oldEnabled;
                GUI.depth = oldDepth;
            }
        }
    }
}
