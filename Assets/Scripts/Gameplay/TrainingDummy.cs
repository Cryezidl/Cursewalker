using UnityEngine;

namespace TCT.Gameplay
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class TrainingDummy : MonoBehaviour, IMeleeTarget
    {
        private const float SeriesTimeout = 1.5f;

        [SerializeField] private SpriteRenderer art;
        private GUIStyle damageLabel;
        private Color baseColor;
        private Quaternion restRotation;
        private float floorY;
        private VerticalKnockback verticalKnockback;
        private float lastHitAt = float.NegativeInfinity;
        private float lastDamage, totalDamage, hitLean;
        private int hits;
        private float flashDuration, flashStrength;
        private Color flashColor;
        float IMeleeTarget.ExecutableHealth => 0f;
        MeleeTargetType IMeleeTarget.TargetType => MeleeTargetType.Dummy;
        bool IMeleeTarget.IsInVerticalKnockback => verticalKnockback.IsActive;
        bool IMeleeTarget.IsAirborne => verticalKnockback.IsActive || transform.position.y > floorY + 0.06f;

        public bool IsAlive => isActiveAndEnabled;

        private void Awake()
        {
            baseColor = art.color;
            restRotation = art.transform.localRotation;
            floorY = transform.position.y;
        }

        void IMeleeTarget.Hit(MeleeHit hit)
        {
            float now = Time.time;
            if (now - lastHitAt > SeriesTimeout)
            {
                hits = 0;
                totalDamage = 0f;
            }

            lastHitAt = now;
            lastDamage = hit.Damage;
            InkFx.DummyHit((Vector2)transform.position + Vector2.up * 0.8f, hit.Direction);
            totalDamage += hit.Damage;
            flashDuration = hit.FlashDuration;
            flashStrength = hit.FlashStrength;
            flashColor = hit.FlashColor;
            float leanDirection = hit.Direction.x != 0f ? hit.Direction.x : hit.Direction.y;
            hitLean = leanDirection * hit.Knockback * 38f;
            if (hit.VerticalKnockback.IsActive) verticalKnockback = hit.VerticalKnockback;
            hits++;
        }

        private void FixedUpdate()
        {
            if (!verticalKnockback.IsActive) return;

            Vector3 position = transform.position;
            position.y = verticalKnockback.Advance(position.y, floorY, float.PositiveInfinity, Time.fixedDeltaTime);
            transform.position = position;
        }

        private void LateUpdate()
        {
            float reaction = flashDuration > 0f ? 1f - Mathf.Clamp01((Time.time - lastHitAt) / flashDuration) : 0f;
            art.color = Color.Lerp(baseColor, flashColor, reaction * flashStrength);
            art.transform.localRotation = restRotation * Quaternion.Euler(0f, 0f, -reaction * hitLean);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || Time.time - lastHitAt > SeriesTimeout) return;
            var camera = Camera.main;
            if (!camera) return;

            Vector3 point = camera.WorldToScreenPoint(transform.position + Vector3.up * 2.15f);
            if (point.z <= 0f) return;

            damageLabel ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
            damageLabel.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 50f), 13, 24);
            damageLabel.normal.textColor = new Color(1f, 0.84f, 0.58f);
            string text = $"{lastDamage:0.#} урона";
            if (hits > 1) text += $"  ·  {hits} поп.  ·  всего {totalDamage:0.#}";

            Vector2 size = damageLabel.CalcSize(new GUIContent(text)) + new Vector2(18f, 6f);
            var rect = new Rect(point.x - size.x * 0.5f, Screen.height - point.y - size.y, size.x, size.y);
            Color previous = GUI.color;
            GUI.color = new Color(0.06f, 0.045f, 0.07f, 0.9f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(rect, text, damageLabel);
        }
    }
}
