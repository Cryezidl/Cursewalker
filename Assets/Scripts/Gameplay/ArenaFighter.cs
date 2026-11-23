using TCT.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TCT.Gameplay
{
    [RequireComponent(typeof(PlayerController), typeof(Player))]
    public sealed class ArenaFighter : MonoBehaviour
    {
        [SerializeField] private ArenaSentinel opponent;
        private ArenaHeroVisuals visuals;
        private DemoExpedition expedition;
        private Player player;
        private PlayerController movement;
        private InputAction strike;
        private WeaponDefinition attackWeapon;
        private float attackStarted, nextAttack, invulnerableUntil, strikeDamage;
        private bool swinging;
        private int direction;
        public float Health { get; private set; }
        public bool Defeated => Health <= 0f;
        public WeaponDefinition VisibleWeapon => Time.time < nextAttack && attackWeapon ? attackWeapon : expedition.Equipped;

        private void Awake()
        {
            visuals = GetComponent<ArenaHeroVisuals>();
            expedition = GetComponent<DemoExpedition>();
            player = GetComponent<Player>();
            movement = GetComponent<PlayerController>();
            strike = new InputAction("Strike", InputActionType.Button, "<Mouse>/leftButton");
            strike.AddBinding("<Keyboard>/j");
        }
        private void OnEnable() => strike.Enable();
        private void OnDisable() => strike.Disable();
        private void OnDestroy() => strike.Dispose();

        private void Update()
        {
            if (expedition.InHub || Defeated) return;
            if (strike.WasPressedThisFrame() && Time.time >= nextAttack)
            {
                attackWeapon = expedition.Equipped;
                strikeDamage = player.Stats.Get(StatsType.AttackDamage);
                direction = movement.FacingDirection;
                attackStarted = Time.time;
                nextAttack = attackStarted + attackWeapon.cooldown;
                swinging = true;
                visuals.Swing(direction, attackWeapon.attackClip);
            }
            if (!swinging || Time.time - attackStarted < visuals.StrikeContactDelay) return;
            Vector2 offset = opponent.transform.position - transform.position;
            float ahead = offset.x * direction;
            bool touches = attackWeapon.edgeStart != attackWeapon.edgeEnd
                ? attackWeapon.TouchesEdge(transform.position, direction, opponent.HitBounds)
                : ahead >= -0.12f && ahead <= attackWeapon.reach && Mathf.Abs(offset.y) <= 0.95f;
            if (opponent.IsAlive && touches)
            {
                opponent.Hit(strikeDamage, direction, attackWeapon);
                swinging = false;
            }
            if (Time.time - attackStarted >= 0.16f) swinging = false;
        }

        public void TakeHit(float damage)
        {
            if (Defeated || expedition.InHub || Time.time < invulnerableUntil) return;
            Health = Mathf.Max(0f, Health - damage);
            invulnerableUntil = Time.time + 0.65f;
            swinging = false;
            visuals.Hit(Defeated);
            if (!Defeated) return;
            movement.enabled = false;
            GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
        }

        public void BeginEncounter(Vector2 position)
        {
            var body = GetComponent<Rigidbody2D>();
            body.position = position;
            body.linearVelocity = Vector2.zero;
            Health = player.Stats.Get(StatsType.Health);
            swinging = false;
            nextAttack = invulnerableUntil = 0f;
            movement.enabled = true;
            visuals.ResetPose();
        }
    }
}
