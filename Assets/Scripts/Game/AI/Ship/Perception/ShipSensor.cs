using CQC.Game.Physics;
using CQC.Game.AI.Utility.Difficulty;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// Everything a sensor may use to decide whether it sees one candidate. Bundled so new inputs can be added without
    /// changing every sensor's signature.
    /// </summary>
    public readonly struct ShipSensorQuery
    {
        public ShipSensorQuery(GameObject owner, in ShipSnapshot self, Object candidate, in ShipSnapshot candidateState,
            UtilityDifficulty difficulty, float time, PhysicsBody ownerBody, PhysicsBody candidateBody)
        {
            Owner = owner;
            Self = self;
            Candidate = candidate;
            CandidateState = candidateState;
            Difficulty = difficulty;
            Time = time;
            OwnerBody = ownerBody;
            CandidateBody = candidateBody;
        }

        /// <summary>The AI ship's GameObject (to ignore its own colliders in line-of-sight casts).</summary>
        public GameObject Owner { get; }

        /// <summary>The AI ship's own state this scan.</summary>
        public ShipSnapshot Self { get; }

        /// <summary>The object being checked; becomes <see cref="ShipContact.Source"/> if seen.</summary>
        public Object Candidate { get; }

        /// <summary>The candidate's true state this scan.</summary>
        public ShipSnapshot CandidateState { get; }

        /// <summary>The agent's difficulty, or null for Default. Pass it to <see cref="ByDifficulty{T}.Get"/>.</summary>
        public UtilityDifficulty Difficulty { get; }

        /// <summary>Game time of the scan.</summary>
        public float Time { get; }

        /// <summary>The AI ship's physics body, looked up once by the caller (see <see cref="PhysicsUtils.BodyOf"/>).</summary>
        public PhysicsBody OwnerBody { get; }

        /// <summary>The candidate's physics body, looked up once by the caller (see <see cref="PhysicsUtils.BodyOf"/>).</summary>
        public PhysicsBody CandidateBody { get; }
    }

    /// <summary>
    /// One complete way of noticing a ship (eyes, radar, hearing gunfire). A ship counts as seen when <b>any</b> of the
    /// pilot's sensors sees it, so put every condition of one sense (range and cone, say) in the same sensor. The asset
    /// is shared by every AI ship: fields are tuning only.
    /// </summary>
    public abstract class ShipSensor : ScriptableObject
    {
        /// <summary>True if this sensor sees <see cref="ShipSensorQuery.CandidateState"/> right now. Don't allocate.</summary>
        public abstract bool CanSee(in ShipSensorQuery query);

        /// <summary>
        /// Scene view debug: draw where this sensor can see from <paramref name="self"/>, in the current Gizmos colour.
        /// Called only from gizmo drawing. Optional; <see cref="DrawArc"/> covers cones and rings.
        /// </summary>
        public virtual void DrawGizmos(in ShipSnapshot self, UtilityDifficulty difficulty) { }

        /// <summary>
        /// Draws a wedge of <paramref name="radius"/> spanning <paramref name="halfAngle"/> either side of
        /// <paramref name="forward"/>; 180 or more draws a full ring.
        /// </summary>
        protected static void DrawArc(Vector2 center, Vector2 forward, float halfAngle, float radius)
        {
            const int segments = 32;
            bool ring = halfAngle >= 180f;
            float span = ring ? 360f : halfAngle * 2f;
            float start = Vector2.SignedAngle(Vector2.up, forward) - span * 0.5f;

            Vector2 previous = center + Rotate(start, radius);
            if (!ring)
                Gizmos.DrawLine(center, previous);

            for (int i = 1; i <= segments; i++)
            {
                Vector2 next = center + Rotate(start + span * i / segments, radius);
                Gizmos.DrawLine(previous, next);
                previous = next;
            }

            if (!ring)
                Gizmos.DrawLine(previous, center);
        }

        // Degrees about Z from +Y, matching ShipSnapshot.HeadingDegrees.
        private static Vector2 Rotate(float degrees, float length)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(-Mathf.Sin(radians), Mathf.Cos(radians)) * length;
        }

        protected static bool HasLineOfSight(in ShipSensorQuery q, PhysicsQuery.QueryFilter filter)
        {
            return !PhysicsUtils.TryRaycastBetween(PhysicsStepper2D.World,
                q.Self.Position, q.CandidateState.Position,
                q.OwnerBody, q.CandidateBody, filter, out _);
        }
    }
}
