using System.Collections.Generic;
using UnityEngine;

namespace TCT.Gameplay
{
    /// Pooled one-shot sound effects for a side-view game: stereo pan and falloff by distance
    /// from the camera instead of 3D audio. Static calls are no-ops without an instance in the scene.
    public sealed class Sfx : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Bank
        {
            public string id;
            public AudioClip[] clips = new AudioClip[0];
            [Range(0f, 1f)] public float volume = 1f;
            [Range(0f, 0.5f)] public float pitchJitter = 0.06f;
            [Tooltip("Minimum seconds between two plays of this bank.")]
            public float cooldown = 0.03f;
        }

        [SerializeField] private Bank[] banks = new Bank[0];
        [SerializeField] private int voices = 16;
        [SerializeField] private float hearing = 16f;

        private static Sfx instance;
        private readonly Dictionary<string, Bank> byId = new();
        private readonly Dictionary<string, float> lastPlayed = new();
        private readonly Dictionary<string, int> lastClip = new();
        private AudioSource[] pool;
        private int next;
        private Camera cam;

        private void Awake()
        {
            instance = this;
            foreach (var b in banks) if (b != null && !string.IsNullOrEmpty(b.id)) byId[b.id] = b;
            pool = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                pool[i] = src;
            }
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        internal static void Play(string id, Vector2 position, float volume = 1f, float pitch = 1f) =>
            instance?.PlayAt(id, position, volume, pitch, true);

        internal static void PlayUi(string id, float volume = 1f) =>
            instance?.PlayAt(id, Vector2.zero, volume, 1f, false);

        internal static AudioSource Loop(string id, Vector2 position, float volume = 1f) =>
            instance ? instance.StartLoop(id, position, volume) : null;

        internal static float Falloff(Vector2 position, out float pan)
        {
            pan = 0f;
            if (!instance) return 0f;
            return instance.Spatial(position, out pan);
        }

        private float Spatial(Vector2 position, out float pan)
        {
            if (!cam) cam = Camera.main;
            pan = 0f;
            if (!cam) return 1f;
            Vector2 d = position - (Vector2)cam.transform.position;
            pan = Mathf.Clamp(d.x / 12f, -0.8f, 0.8f);
            float dist = d.magnitude;
            return Mathf.Clamp01(1f - Mathf.Max(0f, dist - 6f) / hearing);
        }

        private void PlayAt(string id, Vector2 position, float volume, float pitch, bool spatial)
        {
            if (!byId.TryGetValue(id, out var bank) || bank.clips.Length == 0) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(id, out float last) && now - last < bank.cooldown) return;
            float pan = 0f, fall = 1f;
            if (spatial) fall = Spatial(position, out pan);
            float v = volume * bank.volume * fall * GameSettings.Effects;
            if (v <= 0.005f) return;
            lastPlayed[id] = now;

            // never the same clip twice in a row
            int pick = Random.Range(0, bank.clips.Length);
            if (bank.clips.Length > 1 && lastClip.TryGetValue(id, out int prev) && pick == prev)
                pick = (pick + 1) % bank.clips.Length;
            lastClip[id] = pick;

            var src = pool[next];
            next = (next + 1) % pool.Length;
            src.loop = false;
            src.clip = bank.clips[pick];
            src.volume = v;
            src.panStereo = pan;
            src.pitch = pitch * (1f + Random.Range(-bank.pitchJitter, bank.pitchJitter));
            src.Play();
        }

        private AudioSource StartLoop(string id, Vector2 position, float volume)
        {
            if (!byId.TryGetValue(id, out var bank) || bank.clips.Length == 0) return null;
            var go = new GameObject("Loop " + id);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.loop = true;
            src.clip = bank.clips[0];
            src.volume = volume * bank.volume * Spatial(position, out float pan) * GameSettings.Effects;
            src.panStereo = pan;
            src.Play();
            return src;
        }

        internal static float BankVolume(string id) =>
            instance && instance.byId.TryGetValue(id, out var b) ? b.volume : 1f;
    }
}
