using Unity.Cinemachine;
using UnityEngine;

namespace TCT.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class CombatCameraShake : CinemachineExtension
    {
        private float start, duration, amplitude, frequency;

        internal void Shake(float strength, float seconds, float rate)
        {
            start = Time.unscaledTime;
            duration = seconds;
            amplitude = strength * GameSettings.Shake;
            frequency = rate;
        }

        internal void Clear() => duration = 0f;

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase camera,
            CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Finalize) return;
            float elapsed = Time.unscaledTime - start;
            if (elapsed >= duration) return;

            float phase = elapsed * frequency * (2f * Mathf.PI);
            float strength = amplitude * (1f - elapsed / duration);
            state.PositionCorrection += new Vector3(Mathf.Sin(phase), 0.65f * Mathf.Sin(phase * 0.73f), 0f) * strength;
        }
    }
}
