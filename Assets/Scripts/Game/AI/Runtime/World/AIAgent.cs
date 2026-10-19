using CQC.Game.Ship;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// Makes a ship (or any object) visible to bots: registers it with the <see cref="BotWorld"/> while enabled. Every
    /// ship in a match gets one, human or bot; drop it on a target dummy to let bots fight it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AIAgent : MonoBehaviour
    {
        [Tooltip("0 = free for all. Agents sharing a non-zero team are allies.")]
        [SerializeField] private int team;
        [Tooltip("Rough radius for avoidance and aiming, in world units.")]
        [SerializeField, Min(0.05f)] private float radius = 0.8f;
        [Tooltip("Name shown in the AI debugger.")]
        [SerializeField] private string displayName;

        private PhysicsPose pose;
        private ShipMovement movement;
        private ShipHealth health;

        public int Id { get; internal set; }
        public int Team { get => team; set => team = value; }
        public float Radius => radius;
        public string DisplayName { get => string.IsNullOrEmpty(displayName) ? name : displayName; set => displayName = value; }
        /// <summary>Whoever this agent belongs to (a player, a bot participant…), for game code; AI ignores it.</summary>
        public object Owner { get; set; }
        public ShipHealth Health => health;
        public ShipMovement Movement => movement;
        public PhysicsBody Body => pose != null ? pose.body : default;

        private void Awake()
        {
            pose = GetComponentInParent<PhysicsPose>();
            movement = GetComponentInParent<ShipMovement>();
            health = GetComponentInParent<ShipHealth>();
        }

        private void OnEnable()
        {
            if (BotWorld.Current != null)
                BotWorld.Current.Register(this);
        }

        private void OnDisable()
        {
            if (BotWorld.Current != null)
                BotWorld.Current.Unregister(this);
        }

        /// <summary>Reads the current state into <paramref name="data"/>.</summary>
        internal void Snapshot(ref AgentData data)
        {
            var t = transform;
            data.Id = Id;
            data.Position = t.position;
            data.Forward = t.up;
            var body = Body;
            data.Velocity = movement != null ? movement.Velocity : body.isValid ? body.linearVelocity : Vector2.zero;
            data.Radius = radius;
            data.Health01 = health != null ? health.Normalized : 1f;
            data.Alive = isActiveAndEnabled && (health == null || !health.IsDead);
            data.Team = team;
        }
    }
}
