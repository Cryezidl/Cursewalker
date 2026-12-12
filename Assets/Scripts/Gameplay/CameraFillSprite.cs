using UnityEngine;
using UnityEngine.Rendering;

namespace TCT.Gameplay
{
    /// <summary>
    /// Keeps a sprite covering the whole view of an orthographic camera at any zoom,
    /// for painted backdrops and screen overlays. With <see cref="horizontalDrift"/> above
    /// zero the image slides slower than the camera, which reads as distant parallax.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class CameraFillSprite : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [Tooltip("World X where the image is centred on the camera.")]
        [SerializeField] private float anchorX;
        [Tooltip("0 = glued to the camera; 0.05 = slides 5% of the camera travel.")]
        [Range(0f, 0.5f)] [SerializeField] private float horizontalDrift;
        [Tooltip("Extra size so camera shake never reveals an edge.")]
        [SerializeField] private float overscan = 1.04f;
        [SerializeField] private float depth = 20f;

        private SpriteRenderer spriteRenderer;

        private void OnEnable()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            RenderPipelineManager.beginCameraRendering += Fit;
        }

        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Fit;

        private void Fit(ScriptableRenderContext context, Camera rendering)
        {
            if (view == null || rendering != view || spriteRenderer.sprite == null) return;

            float height = 2f * view.orthographicSize * overscan;
            float width = height * view.aspect;
            Vector2 native = spriteRenderer.sprite.bounds.size;
            float scale = Mathf.Max(height / native.y, width / native.x);
            Vector3 camera = view.transform.position;

            float spare = Mathf.Max(0f, native.x * scale - width) * 0.5f;
            float slide = Mathf.Clamp(-(camera.x - anchorX) * horizontalDrift, -spare, spare);

            transform.localScale = new Vector3(scale, scale, 1f);
            transform.position = new Vector3(camera.x + slide, camera.y, camera.z + depth);
        }
    }
}
