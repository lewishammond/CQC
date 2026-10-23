using Unity.U2D.Physics;
using UnityEngine;
using CQC.Game.AI.Utility.Difficulty;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>Eyes: sees ships within range and inside a cone around the nose.</summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Sensors/View Cone", order = -835)]
    public sealed class ViewConeSensor : ShipSensor
    {
        [Tooltip("How far it sees, in metres.")]
        [SerializeField] private ByDifficulty<float> m_Range = new(40f);

        [Tooltip("Half the cone's width, in degrees off the nose (90 = everything in front).")]
        [SerializeField] private ByDifficulty<float> m_HalfAngle = new(60f);

        public override bool CanSee(in ShipSensorQuery query)
        {
            float range = m_Range.Get(query.Difficulty);
            float halfAngle = m_HalfAngle.Get(query.Difficulty);

            // From me to them: its length is the distance, its direction is where they are.
            Vector2 offset = query.CandidateState.Position - query.Self.Position;

            if (offset.sqrMagnitude > range * range)
                return false;

            // 0 = dead ahead, 180 = directly behind.
            if (Vector2.Angle(query.Self.Forward, offset) > halfAngle)
                return false;
            
            return HasLineOfSight(in query, PhysicsQuery.QueryFilter.defaultFilter);
        }

        public override void DrawGizmos(in ShipSnapshot self, UtilityDifficulty difficulty) =>
            DrawArc(self.Position, self.Forward, m_HalfAngle.Get(difficulty), m_Range.Get(difficulty));
    }
}
