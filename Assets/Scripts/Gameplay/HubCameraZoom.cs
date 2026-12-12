using Unity.Cinemachine;
using UnityEngine;

namespace TCT.Gameplay
{
    /// <summary>
    /// Frames the safe area (start + hub) closer, like the concept art, and eases back
    /// to the wider combat view on the road.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public sealed class HubCameraZoom : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private VillageRoute route;
        [SerializeField] private float hubSize = 2.6f;
        [SerializeField] private float hubOffsetY = 1.2f;
        [Tooltip("How far past the hub boundary the zoom eases out.")]
        [SerializeField] private float blendDistance = 5f;
        [SerializeField] private float smoothTime = 0.35f;

        private CinemachineCamera cinemachine;
        private CinemachinePositionComposer composer;
        private CinemachineConfiner2D confiner;
        private float routeSize, routeOffsetY, weight, velocity;

        private void Awake()
        {
            cinemachine = GetComponent<CinemachineCamera>();
            composer = GetComponent<CinemachinePositionComposer>();
            confiner = GetComponent<CinemachineConfiner2D>();
            routeSize = cinemachine.Lens.OrthographicSize;
            if (composer != null) routeOffsetY = composer.TargetOffset.y;
            weight = TargetWeight();
            Apply();
        }

        private void LateUpdate()
        {
            if (cinemachine.Follow != target) return;

            weight = Mathf.SmoothDamp(weight, TargetWeight(), ref velocity, smoothTime);
            Apply();
        }

        private float TargetWeight()
        {
            if (target == null || route == null) return 0f;
            float pastHub = target.position.x - route.HubEnd;
            return 1f - Mathf.SmoothStep(0f, 1f, pastHub / blendDistance);
        }

        private void Apply()
        {
            float size = Mathf.Lerp(routeSize, hubSize, weight);
            if (Mathf.Abs(cinemachine.Lens.OrthographicSize - size) < 0.0005f) return;

            LensSettings lens = cinemachine.Lens;
            lens.OrthographicSize = size;
            cinemachine.Lens = lens;
            if (composer != null)
            {
                Vector3 offset = composer.TargetOffset;
                offset.y = Mathf.Lerp(routeOffsetY, hubOffsetY, weight);
                composer.TargetOffset = offset;
            }
            if (confiner != null) confiner.InvalidateLensCache();
        }
    }
}
