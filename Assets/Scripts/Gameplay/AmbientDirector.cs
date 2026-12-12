using UnityEngine;

namespace TCT.Gameplay
{
    /// Zone-driven ambience and music: wind everywhere, burning village crackle, the hub campfire
    /// (by distance), and two music loops crossfaded between the hub side and the route.
    public sealed class AmbientDirector : MonoBehaviour
    {
        [System.Serializable]
        public struct Zone
        {
            public float fromX, toX;
            [Range(0f, 1f)] public float wind, fire, hubMusic, routeMusic;
        }

        [SerializeField] private AudioClip wind, fire, musicHub, musicRoute;
        [SerializeField] private Transform campfire;
        [SerializeField] private float campfireRange = 9f;
        [SerializeField] private Zone[] zones = new Zone[0];
        [SerializeField] private float blend = 5f;
        [SerializeField] private float fadeSpeed = 0.5f;
        [SerializeField, Range(0f, 1f)] private float musicLevel = 0.55f, ambienceLevel = 0.8f;

        private AudioSource sWind, sFire, sCamp, sHub, sRoute;
        private Camera cam;
        private DemoExpedition expedition;

        private void Awake()
        {
            sWind = Make(wind);
            sFire = Make(fire);
            sCamp = Make(fire);
            sHub = Make(musicHub);
            sRoute = Make(musicRoute);
            if (sCamp) sCamp.pitch = 0.85f;
        }

        private AudioSource Make(AudioClip clip)
        {
            if (!clip) return null;
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.timeSamples = Random.Range(0, clip.samples);
            src.Play();
            return src;
        }

        private void Update()
        {
            if (!cam) cam = Camera.main;
            if (!expedition) expedition = FindFirstObjectByType<DemoExpedition>();
            if (!cam) return;
            float x = cam.transform.position.x;

            float w = 0f, f = 0f, h = 0f, r = 0f, total = 0f;
            foreach (var z in zones)
            {
                float k = Weight(x, z);
                if (k <= 0f) continue;
                w += z.wind * k; f += z.fire * k; h += z.hubMusic * k; r += z.routeMusic * k; total += k;
            }
            if (total > 0f) { w /= total; f /= total; h /= total; r /= total; }

            // the bell-ringer brings his own sound: duck the music during the fight
            if (expedition && (expedition.BelfryFightActive || expedition.BelfryIntroActive)) { h *= 0.2f; r *= 0.25f; }

            float amb = ambienceLevel * GameSettings.Effects;
            float mus = musicLevel * GameSettings.Music;
            Fade(sWind, w * amb, 0f);
            Fade(sFire, f * amb, 0f);
            Fade(sHub, h * mus, 0f);
            Fade(sRoute, r * mus, 0f);
            if (sCamp && campfire)
            {
                float d = Mathf.Abs(campfire.position.x - x);
                float pan = Mathf.Clamp((campfire.position.x - x) / 10f, -0.7f, 0.7f);
                Fade(sCamp, Mathf.Clamp01(1f - d / campfireRange) * 0.9f * amb, pan);
            }
        }

        private float Weight(float x, Zone z)
        {
            if (x >= z.fromX && x <= z.toX) return 1f;
            float d = x < z.fromX ? z.fromX - x : x - z.toX;
            return Mathf.Clamp01(1f - d / blend) * 0.999f;
        }

        private void Fade(AudioSource s, float target, float pan)
        {
            if (!s) return;
            s.volume = Mathf.MoveTowards(s.volume, target, fadeSpeed * Time.unscaledDeltaTime);
            s.panStereo = Mathf.Lerp(s.panStereo, pan, 4f * Time.unscaledDeltaTime);
        }
    }
}
