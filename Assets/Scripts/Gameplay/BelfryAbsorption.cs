using System.Collections.Generic;
using UnityEngine;

namespace TCT.Gameplay
{
    internal sealed class BelfryAbsorption
    {
        internal const float Duration = 2.45f;
        private static readonly Color Blood = new(0.94f, 0.08f, 0.25f);

        private readonly struct Body
        {
            public readonly BloodEnemy Enemy;
            public readonly SpriteRenderer Art;
            public readonly Color Color;
            public readonly Vector3 Scale;
            public readonly float Delay;

            public Body(BloodEnemy enemy, SpriteRenderer art, float delay)
            {
                Enemy = enemy;
                Art = art;
                Color = art.color;
                Scale = art.transform.localScale;
                Delay = delay;
            }
        }

        private readonly struct Fragment
        {
            public readonly Vector2 Source, Drift;
            public readonly float Delay, Travel, Size;
            public readonly Color Color;

            public Fragment(Vector2 source, Vector2 drift, float delay, float travel, float size, Color color)
            {
                Source = source;
                Drift = drift;
                Delay = delay;
                Travel = travel;
                Size = size;
                Color = color;
            }
        }

        private readonly List<Body> bodies = new();
        private readonly List<Fragment> fragments = new();
        private readonly ParticleSystem particles;
        private readonly ParticleSystem.Particle[] samples;
        private readonly Material material;

        internal BelfryAbsorption(Transform boss, BloodEnemy[] enemies, Vector2 chest, Vector2? heroSource = null)
        {
            foreach (var enemy in enemies)
            {
                if (!enemy) continue;
                bool alive = enemy.IsAlive;
                var art = enemy.BeginBelfryDissolve();
                if (!alive || !art.enabled || !art.sprite)
                {
                    RemoveBody(enemy);
                    continue;
                }

                Bounds bounds = art.bounds;
                float distance = Vector2.Distance(bounds.center, chest);
                float delay = 0.16f + Mathf.Clamp01(distance / 25f) * 0.16f + Random.Range(0f, 0.22f);
                bodies.Add(new Body(enemy, art, delay));
                int count = enemy.IsRat ? 7 : 12;
                for (int i = 0; i < count; i++)
                {
                    Vector2 source = new(Random.Range(bounds.min.x, bounds.max.x), Random.Range(bounds.min.y, bounds.max.y));
                    Vector2 drift = new(Random.Range(-1.35f, 1.35f), Random.Range(0.6f, 2.25f));
                    float release = delay + Random.Range(0.03f, 0.48f);
                    float travel = Random.Range(0.72f, 1.27f) + Mathf.Clamp01(distance / 36f) * 0.15f;
                    var color = Color.Lerp(new Color(0.36f, 0.035f, 0.082f), new Color(1f, 0.44f, 0.48f), Random.value);
                    fragments.Add(new Fragment(source, drift, release, travel, Random.Range(0.10f, 0.26f), color));
                }
            }

            if (heroSource.HasValue)
            {
                for (int i = 0; i < 16; i++)
                {
                    Vector2 source = heroSource.Value + Random.insideUnitCircle * 0.4f;
                    Vector2 drift = new(Random.Range(-0.7f, 0.7f), Random.Range(0.25f, 1.2f));
                    fragments.Add(new Fragment(source, drift, Random.Range(0.04f, 0.42f),
                        Random.Range(0.7f, 1.2f), Random.Range(0.12f, 0.24f), Blood));
                }
            }

            // The afterglow also gives the entrance a readable beat when the area is already clear.
            for (int i = 0; i < 24; i++)
            {
                Vector2 direction = Random.insideUnitCircle.normalized;
                fragments.Add(new Fragment(chest + direction * Random.Range(0.6f, 2.3f), direction * 0.6f,
                    Random.Range(1.48f, 1.88f), Random.Range(0.18f, 0.45f), Random.Range(0.07f, 0.18f), Blood));
            }

            var effect = new GameObject("Поглощение монстров");
            effect.SetActive(false);
            effect.transform.SetParent(boss, false);
            particles = effect.AddComponent<ParticleSystem>();
            samples = new ParticleSystem.Particle[fragments.Count];
            var main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = samples.Length;
            main.playOnAwake = false;
            var emission = particles.emission;
            emission.enabled = false;
            var renderer = effect.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = 29;
            material = new Material(Shader.Find("Sprites/Default"));
            renderer.sharedMaterial = material;
            effect.SetActive(true);
            particles.Play();
        }

        internal void Render(float elapsed, Vector2 chest)
        {
            foreach (var body in bodies)
            {
                if (!body.Enemy || !body.Enemy.gameObject.activeSelf || elapsed < body.Delay) continue;
                float dissolve = Mathf.Clamp01((elapsed - body.Delay) / 0.51f);
                if (dissolve >= 1f)
                {
                    RemoveBody(body.Enemy);
                    continue;
                }

                Color color = Color.Lerp(body.Color, Blood, dissolve);
                color.a = body.Color.a * (1f - dissolve * dissolve);
                body.Art.color = color;
                body.Art.transform.localScale = Vector3.Scale(body.Scale,
                    new Vector3(1f - 0.38f * dissolve, 1f - 0.58f * dissolve, 1f));
            }

            int count = 0;
            foreach (var fragment in fragments)
            {
                float t = (elapsed - fragment.Delay) / fragment.Travel;
                if (t <= 0f || t >= 1f) continue;
                float suction = t * t * (3f - 2f * t);
                Vector2 position = Vector2.Lerp(fragment.Source, chest, suction) + fragment.Drift * Mathf.Sin(Mathf.PI * t);
                Color color = fragment.Color;
                color.a = Mathf.Min(1f, t * 9f) * (1f - Mathf.InverseLerp(0.78f, 1f, t));
                samples[count++] = new ParticleSystem.Particle
                {
                    position = position,
                    startColor = color,
                    startSize = fragment.Size * Mathf.Lerp(1f, 0.38f, suction),
                    startLifetime = 1f,
                    remainingLifetime = 1f,
                    rotation = t * 270f + fragment.Delay * 90f
                };
            }
            particles.SetParticles(samples, count);
        }

        internal void End()
        {
            foreach (var body in bodies)
                if (body.Enemy && body.Enemy.gameObject.activeSelf) RemoveBody(body.Enemy);
            if (particles) Object.Destroy(particles.gameObject);
            if (material) Object.Destroy(material);
        }

        private static void RemoveBody(BloodEnemy enemy)
        {
            enemy.gameObject.SetActive(false);
            Object.Destroy(enemy.gameObject);
        }
    }
}
