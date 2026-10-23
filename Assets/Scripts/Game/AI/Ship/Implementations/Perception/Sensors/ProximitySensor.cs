using CQC.Game.Physics;
using CQC.Game.AI.Utility.Difficulty;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>Awareness: notices any ship close enough, whichever way it is facing.</summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Sensors/Proximity", order = -834)]
    public sealed class ProximitySensor : ShipSensor
    {
        [Tooltip("Radius in metres within which a ship is noticed from any direction.")]
        [SerializeField] private ByDifficulty<float> radius = new(12f);

        public override bool CanSee(in ShipSensorQuery query)
        {
            float radius = this.radius.Get(query.Difficulty);

            Vector2 from = query.Self.Position;
            Vector2 to = query.CandidateState.Position;
            if ((to - from).sqrMagnitude > radius * radius)
                return false;

            // Seen unless something other than the two ships is in the way.
            return HasLineOfSight(in query, PhysicsQuery.QueryFilter.defaultFilter);
        }

        public override void DrawGizmos(in ShipSnapshot self, UtilityDifficulty difficulty) =>
            DrawArc(self.Position, self.Forward, 180f, radius.Get(difficulty));
    }
}
