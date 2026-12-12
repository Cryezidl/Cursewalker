using UnityEngine;

namespace TCT.Gameplay
{
    /// Loops a few hand-drawn frames (campfire flames etc.) with a slight random rhythm
    /// and a breathing scale, so the loop never reads as mechanical.
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SpriteFlipbook : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField] private float framesPerSecond = 9f;
        [SerializeField, Range(0f, 0.5f)] private float jitter = 0.3f;
        [SerializeField, Range(0f, 0.2f)] private float breathe = 0.06f;
        private SpriteRenderer sr;
        private int index;
        private float next;
        private Vector3 baseScale;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            baseScale = transform.localScale;
            index = frames != null && frames.Length > 0 ? Random.Range(0, frames.Length) : 0;
        }

        private void Update()
        {
            if (frames == null || frames.Length == 0) return;
            if (Time.time >= next)
            {
                int step = frames.Length > 2 ? Random.Range(1, frames.Length) : 1;
                index = (index + step) % frames.Length;
                sr.sprite = frames[index];
                next = Time.time + (1f / framesPerSecond) * (1f + Random.Range(-jitter, jitter));
            }
            float t = Time.time;
            float s = 1f + breathe * (Mathf.Sin(t * 7.3f) * 0.6f + Mathf.Sin(t * 12.1f) * 0.4f);
            transform.localScale = new Vector3(baseScale.x * (2f - s), baseScale.y * s, baseScale.z);
        }
    }
}
