using UnityEngine;
using UnityEngine.Rendering;

namespace TCT.Gameplay
{
    /// Endless horizontally tiling mist band: drifts with the wind and scrolls with a
    /// parallax factor relative to the camera. The sprite must be imported with wrap Repeat.
    [ExecuteAlways, RequireComponent(typeof(SpriteRenderer))]
    public sealed class DriftingMist : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float parallax = 0.7f;   // 1 = glued to the camera
        [SerializeField] private float windSpeed = 0.15f;                // world units per second
        [SerializeField] private float baseY = 1.5f;
        [SerializeField] private float height = 3f;
        [SerializeField] private float bobAmount = 0.05f;
        [SerializeField] private float bobSpeed = 0.2f;
        [SerializeField, Range(0f, 1f)] private float breathe = 0.15f;  // alpha pulsing
        private SpriteRenderer sr;
        [SerializeField, Range(0f, 1f)] private float opacity = 0.5f;

        private void OnEnable()
        {
            sr = GetComponent<SpriteRenderer>();
            sr.drawMode = SpriteDrawMode.Tiled;
            RenderPipelineManager.beginCameraRendering += Place;
        }

        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Place;

        private void Place(ScriptableRenderContext _, Camera cam)
        {
            if (!cam.orthographic || cam.cameraType == CameraType.Preview || !sr || !sr.sprite) return;
            float spriteW = sr.sprite.bounds.size.x, spriteH = sr.sprite.bounds.size.y;
            float scaleY = height / spriteH;
            float tile = spriteW * scaleY;                       // one repeat in world units
            float viewW = cam.orthographicSize * 2f * cam.aspect;
            float t = Application.isPlaying ? Time.time : (float)UnityEditor_Time();
            float shift = Mathf.Repeat(cam.transform.position.x * (parallax - 1f) + t * windSpeed, tile);
            transform.localScale = new Vector3(scaleY, scaleY, 1f);
            sr.size = new Vector2((viewW + tile * 2f) / scaleY, spriteH);
            float y = baseY + Mathf.Sin(t * bobSpeed) * bobAmount;
            transform.position = new Vector3(cam.transform.position.x + shift - tile, y, transform.position.z);
            var c = sr.color;
            c.a = opacity * (1f - breathe + breathe * (0.5f + 0.5f * Mathf.Sin(t * 0.31f + baseY)));
            sr.color = c;
        }

        private static double UnityEditor_Time()
        {
#if UNITY_EDITOR
            return UnityEditor.EditorApplication.timeSinceStartup;
#else
            return Time.time;
#endif
        }
    }
}
