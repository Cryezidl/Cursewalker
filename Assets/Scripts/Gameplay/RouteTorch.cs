using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TCT.Gameplay
{
    [RequireComponent(typeof(Light2D))]
    public sealed class RouteTorch : MonoBehaviour
    {
        private Light2D lightSource;
        private float intensity;
        private float seed;

        private void Awake()
        {
            lightSource = GetComponent<Light2D>();
            intensity = lightSource.intensity;
            seed = transform.position.x * 11.39f;
        }

        private void Update()
        {
            float flicker = Mathf.PerlinNoise(seed, Time.time * 6f);
            lightSource.intensity = intensity * Mathf.Lerp(0.76f, 1.18f, flicker);
        }
    }
}
