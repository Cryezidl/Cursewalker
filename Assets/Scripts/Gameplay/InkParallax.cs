using UnityEngine;

namespace TCT.Gameplay
{
    /// <summary>
    /// Far scenery that slides slower than the camera. The object shows exactly where it was
    /// placed when the camera is centred on its authored X, so layout does not depend on where
    /// the camera starts.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class InkParallax : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [Tooltip("0 = fixed in the world, 1 = glued to the camera.")]
        [Range(0f, 1f)] [SerializeField] private float follow = 0.5f;

        private float anchorX;

        private void Awake()
        {
            anchorX = transform.position.x;
            if (!view) view = Camera.main;
        }

        private void LateUpdate()
        {
            if (!view) return;
            var p = transform.position;
            p.x = anchorX + (view.transform.position.x - anchorX) * follow;
            transform.position = p;
        }
    }
}
