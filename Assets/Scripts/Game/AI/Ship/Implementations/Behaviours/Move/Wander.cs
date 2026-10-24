using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Roams the arena when there is nothing to fight, so the ship keeps moving instead of sitting still. Has no
    /// target; it is the fallback when no other move scores. Only picks waypoints it can fly straight to without
    /// hitting a wall, and picks a new one if the way ahead becomes blocked.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Wander", order = -823)]
    public sealed class Wander : ShipMoveBehaviour<Wander.State>
    {
        /// <summary>Per-ship runtime values.</summary>
        public sealed class State
        {
            /// <summary>Where the ship was when it started wandering this time; waypoints stay near it.</summary>
            public Vector2 Home;
            public Vector2 Waypoint;
            /// <summary>Game time to give up on the waypoint and pick another.</summary>
            public float GiveUpAt;
            public PhysicsBody OwnBody;
        }

        [Tooltip("Waypoints are picked within this many metres of where the ship started wandering.")]
        [SerializeField, Min(1f)] private float roamRadius = 25f;

        [Tooltip("Pick a new waypoint after this many seconds even if we haven't reached it.")]
        [SerializeField, Min(0.5f)] private float giveUpSeconds = 6f;

        [Tooltip("Metres from the waypoint that count as there.")]
        [SerializeField, Min(0.1f)] private float arriveRadius = 3f;

        [Tooltip("0 = drift lazily, 1 = as fast as possible.")]
        [SerializeField, Range(0f, 1f)] private float urgency = 0.3f;

        [Tooltip("Metres of space kept between the flight path and any wall: about the ship's half-width plus a margin.")]
        [SerializeField, Min(0f)] private float wallClearance = 2.5f;

        [Tooltip("Random waypoints tried before settling for the clearest direction found.")]
        [SerializeField, Range(1, 16)] private int pickAttempts = 8;

        protected override void Enter(in ShipPilotContext ctx, State state)
        {
            // Fresh each time, so after a respawn the ship roams around where it is now, not its old spawn.
            state.Home = ctx.Self.Position;
            state.OwnBody = WallProbe.FindOwnBody(ctx.Owner);
            PickWaypoint(in ctx, state);
        }

        protected override void Tick(in ShipPilotContext ctx, State state, ref MoveIntent move)
        {
            Vector2 position = ctx.Self.Position;
            float distance = Vector2.Distance(position, state.Waypoint);
            bool arrived = distance <= arriveRadius;
            // One ray a step: something (usually another ship, or drift off the line) now blocks the way.
            bool blocked = !arrived && !IsCentreLineClear(position, state.Waypoint, distance, state.OwnBody);
            if (arrived || blocked || ctx.Time >= state.GiveUpAt)
                PickWaypoint(in ctx, state);

            move.GoTo(state.Waypoint, urgency, arriveRadius * 0.5f);
        }

        private void PickWaypoint(in ShipPilotContext ctx, State state)
        {
            state.GiveUpAt = ctx.Time + giveUpSeconds;
            Vector2 from = ctx.Self.Position;

            // Fallback: the furthest safe point along the clearest direction tried.
            Vector2 bestDirection = ctx.Random.OnUnitCircle();
            float bestReach = -1f;

            for (int i = 0; i < pickAttempts; i++)
            {
                Vector2 candidate = state.Home + ctx.Random.InsideUnitCircle() * roamRadius;
                Vector2 offset = candidate - from;
                float distance = offset.magnitude;
                if (distance < arriveRadius * 2f)
                    continue;

                Vector2 direction = offset / distance;
                float reach = PathReach(from, direction, distance + wallClearance, state.OwnBody) - wallClearance;
                if (reach >= distance)
                {
                    state.Waypoint = candidate;
                    return;
                }
                if (reach > bestReach)
                {
                    bestReach = reach;
                    bestDirection = direction;
                }
            }

            state.Waypoint = from + bestDirection * Mathf.Max(0f, bestReach);
        }

        /// <summary>
        /// How far the ship can fly along <paramref name="direction"/>, checking the centre line and both edges of a
        /// corridor <see cref="wallClearance"/> wide each side, so it doesn't clip walls with its wings.
        /// </summary>
        private float PathReach(Vector2 from, Vector2 direction, float length, PhysicsBody ownBody)
        {
            Vector2 side = new Vector2(-direction.y, direction.x) * wallClearance;
            float reach = WallProbe.ClearDistance(from, direction, length, ownBody);
            reach = Mathf.Min(reach, WallProbe.ClearDistance(from + side, direction, length, ownBody));
            return Mathf.Min(reach, WallProbe.ClearDistance(from - side, direction, length, ownBody));
        }

        private bool IsCentreLineClear(Vector2 from, Vector2 to, float distance, PhysicsBody ownBody)
        {
            if (distance <= Mathf.Epsilon)
                return true;
            Vector2 direction = (to - from) / distance;
            return WallProbe.ClearDistance(from, direction, distance, ownBody) >= distance;
        }
    }
}
