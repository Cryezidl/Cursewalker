using UnityEngine;

namespace TCT.Gameplay
{
    [DefaultExecutionOrder(1000)]
    public sealed class RouteParallax : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private Vector2 travel;

        private Vector3 origin;
        private Vector2 viewOrigin;

        private void Awake()
        {
            origin = transform.position;
            viewOrigin = view.transform.position;
        }

        private void LateUpdate()
        {
            Vector2 displacement = (Vector2)view.transform.position - viewOrigin;
            transform.position = origin + (Vector3)Vector2.Scale(displacement, travel);
        }
    }
}
