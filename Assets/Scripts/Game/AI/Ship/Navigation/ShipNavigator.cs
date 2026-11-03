using CQC.Game.Physics;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Navigation
{
    /// <summary>
    /// One pilot's navigation, run by <see cref="ShipPilot"/> between the Move behaviour and the translators. Rewrites
    /// the move intent so the ship gets there like a confident player:
    /// <list type="number">
    /// <item>Go-to points with no straight line through the clearance grid get a planned path. The ship steers at the
    /// next waypoint, flies through it without braking (braking only for the end of the path), and slows only as much
    /// as the next corner and the room either side need.</item>
    /// <item>Every move is checked with hull probes against the live world (ships, loose asteroids, debris). When
    /// something is in the way the ship turns to the clearest nearby direction and only brakes if it must.</item>
    /// </list>
    /// Intents marked <see cref="MoveIntent.Direct"/> are left alone.
    /// </summary>
    public sealed class ShipNavigator
    {
        private readonly ShipNavigationSettings m_Settings;
        private readonly NavPathRequest m_Request = new();
        private readonly NavProbeSet m_Probes;
        private readonly float[] m_Angles;

        private PhysicsBody m_OwnBody;
        private Object m_TargetSource;
        private PhysicsBody m_TargetBody;
        private int m_PathVersion = -1;
        private int m_Waypoint;
        private bool m_Following;
        private float m_NextReplan;

        public ShipNavigator(ShipNavigationSettings settings)
        {
            m_Settings = settings;
            float[] fan = settings.probeAngles ?? System.Array.Empty<float>();
            m_Angles = new float[1 + fan.Length * 2];
            for (int i = 0; i < fan.Length; i++)
            {
                m_Angles[1 + i * 2] = fan[i];
                m_Angles[2 + i * 2] = -fan[i];
            }
            m_Probes = new NavProbeSet(m_Angles.Length);
        }

        /// <summary>True while steering along a planned path (for debug).</summary>
        public bool IsFollowingPath => m_Following;

        /// <summary>The current planned path (for debug); valid while <see cref="IsFollowingPath"/>.</summary>
        public NavPathRequest Path => m_Request;

        /// <summary>The waypoint being steered at (for debug).</summary>
        public int WaypointIndex => m_Waypoint;

        /// <summary>The latest hull probes (for debug).</summary>
        public NavProbeSet Probes => m_Probes;

        public void Route(in ShipPilotContext ctx, ref MoveIntent move)
        {
            if (!m_Settings.enabled || !move.IsSet || move.Direct)
            {
                m_Following = false;
                return;
            }

            if (!m_OwnBody.isValid)
                m_OwnBody = PhysicsUtils.BodyOf(ctx.Owner);

            float top = Mathf.Max(0.1f, ctx.Kinematics.TopSpeed);
            float braking = top / Mathf.Max(0.05f, ctx.Kinematics.StopTime) * m_Settings.brakingMargin;
            float boldness = ctx.Boldness;
            float speedScale = 1f + boldness * m_Settings.boldSpeedBonus;
            float hull = m_Settings.hullRadius;
            float required = hull + m_Settings.Margin(ctx.Skill, boldness);

            if (move.Mode == MoveMode.ToPoint)
                FollowPath(in ctx, ref move, top, braking, speedScale, hull, required);
            else
                m_Following = false;

            AvoidLive(in ctx, ref move, top, braking, hull);
        }

        private void FollowPath(in ShipPilotContext ctx, ref MoveIntent move, float top, float braking, float speedScale,
            float hull, float required)
        {
            if (!NavWorld.HasGrid)
            {
                m_Following = false;
                return;
            }

            NavGridView grid = NavWorld.Grid;
            Vector2 self = ctx.Self.Position;
            Vector2 goal = move.Point;
            float grace = required + grid.CellSize;

            // A tight lane slows the ship whether or not it needs a path.
            float spare = grid.ClearanceAt(self) - hull;
            float tightLimit = top * Mathf.Lerp(m_Settings.tightSpeed, 1f, Mathf.Clamp01(spare / m_Settings.wideClearance)) * speedScale;

            if (grid.SegmentClear(self, goal, required, grace))
            {
                m_Following = false;
                move.SpeedLimit = Min(move.SpeedLimit, tightLimit);
                return;
            }

            bool goalMoved = Vector2.Distance(m_Request.Goal, goal) > m_Settings.goalMoveToReplan;
            if (!m_Request.IsPending && (m_Request.Version == 0 || goalMoved || ctx.Time >= m_NextReplan || !m_Following))
            {
                NavWorld.RequestPath(m_Request, self, goal, required, grace);
                m_NextReplan = ctx.Time + m_Settings.replanInterval;
            }

            var waypoints = m_Request.Waypoints;
            if (waypoints.Count == 0 || Vector2.Distance(m_Request.Goal, goal) > m_Settings.goalMoveToReplan * 2f)
            {
                // No usable path yet: keep the behaviour's intent; the live probes still keep the hull off walls.
                m_Following = false;
                move.SpeedLimit = Min(move.SpeedLimit, tightLimit);
                return;
            }

            if (m_Request.Version != m_PathVersion)
            {
                m_PathVersion = m_Request.Version;
                m_Waypoint = 0;
            }
            m_Following = true;

            // Skip ahead to the farthest waypoint already in a clear straight line, then look ahead near corners.
            int last = waypoints.Count - 1;
            while (m_Waypoint < last && grid.SegmentClear(self, waypoints[m_Waypoint + 1], required, grace))
                m_Waypoint++;
            if (m_Waypoint < last && Vector2.Distance(self, waypoints[m_Waypoint]) < m_Settings.lookAhead)
                m_Waypoint++;

            Vector2 next = waypoints[m_Waypoint];
            float toNext = Vector2.Distance(self, next);
            float remaining = toNext;
            for (int i = m_Waypoint; i < last; i++)
                remaining += Vector2.Distance(waypoints[i], waypoints[i + 1]);

            float cornerLimit = float.PositiveInfinity;
            if (m_Waypoint < last)
            {
                Vector2 inbound = next - self;
                Vector2 outbound = waypoints[m_Waypoint + 1] - next;
                float angle = Vector2.Angle(inbound, outbound);
                float cornerSpeed = top * Mathf.Lerp(1f, m_Settings.cornerSpeed, Mathf.Clamp01(angle / 90f))
                                    * (angle > 90f ? Mathf.Lerp(1f, 0.6f, (angle - 90f) / 90f) : 1f) * speedScale;
                // Fastest speed that can still slow to the corner speed by the time it gets there.
                cornerLimit = Mathf.Sqrt(cornerSpeed * cornerSpeed + 2f * braking * toNext);
            }

            if (m_Waypoint < last)
            {
                move.BrakeDistance = Mathf.Max(move.BrakeDistance, remaining - move.ArriveRadius);
                move.ArriveRadius = 0f;
            }
            move.Point = next;
            move.SpeedLimit = Min(move.SpeedLimit, Mathf.Min(cornerLimit, tightLimit));
        }

        private void AvoidLive(in ShipPilotContext ctx, ref MoveIntent move, float top, float braking, float hull)
        {
            Vector2 self = ctx.Self.Position;
            Vector2 wanted = move.Mode == MoveMode.ToPoint ? move.Point - self : move.Velocity;
            if (wanted.sqrMagnitude < 1e-4f)
                return;
            Vector2 direction = wanted.normalized;

            // Ignore the body we are chasing or escorting: reaching it is the point.
            Object targetSource = ctx.Target?.Source;
            if (targetSource != m_TargetSource)
            {
                m_TargetSource = targetSource;
                m_TargetBody = targetSource != null ? PhysicsUtils.BodyOf(targetSource) : default;
            }

            float speed = ctx.Self.Velocity.magnitude;
            float length = Mathf.Clamp(speed * m_Settings.probeSeconds + hull, m_Settings.minProbeLength, m_Settings.maxProbeLength);

            // Read last step's results before queuing this step's probes.
            if (m_Probes.HasResults)
                Steer(ref move, self, direction, wanted.magnitude, top, braking, hull);

            m_Probes.Origin = self;
            m_Probes.Radius = hull * 0.9f;
            m_Probes.IgnoreA = m_OwnBody;
            m_Probes.IgnoreB = m_TargetBody;
            for (int i = 0; i < m_Angles.Length; i++)
                m_Probes.Directions[i] = Rotate(direction, m_Angles[i]) * length;
            NavWorld.SubmitProbes(m_Probes);
        }

        private void Steer(ref MoveIntent move, Vector2 self, Vector2 direction, float wantedDistance, float top, float braking, float hull)
        {
            Vector2[] sampled = m_Probes.SampledDirections;
            float[] free = m_Probes.Free;

            int ahead = -1;
            float aheadDot = -2f;
            for (int i = 0; i < sampled.Length; i++)
            {
                float dot = Vector2.Dot(sampled[i].normalized, direction);
                if (dot > aheadDot)
                {
                    aheadDot = dot;
                    ahead = i;
                }
            }
            if (ahead < 0 || aheadDot < 0.8f)
                return;

            float aheadFree = free[ahead] * sampled[ahead].magnitude;
            // Nothing in the way, or the goal comes before the obstacle.
            if (free[ahead] >= 0.999f || (move.Mode == MoveMode.ToPoint && aheadFree >= wantedDistance))
                return;

            int best = ahead;
            float bestScore = aheadFree;
            for (int i = 0; i < sampled.Length; i++)
            {
                float length = sampled[i].magnitude;
                if (length < 1e-3f)
                    continue;
                float alignment = Vector2.Dot(sampled[i] / length, direction);
                float score = free[i] * length * (0.55f + 0.45f * alignment);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            Vector2 bestDirection = sampled[best].normalized;
            float bestFree = free[best] * sampled[best].magnitude;
            if (best != ahead)
            {
                if (move.Mode == MoveMode.ToPoint)
                {
                    float reach = Mathf.Min(bestFree, wantedDistance);
                    move.BrakeDistance = Mathf.Max(move.BrakeDistance, wantedDistance - move.ArriveRadius);
                    move.ArriveRadius = 0f;
                    move.Point = self + bestDirection * Mathf.Max(hull, reach);
                }
                else
                {
                    move.Velocity = bestDirection * move.Velocity.magnitude;
                }
            }

            // Only brake as hard as the free space along the chosen line demands.
            float room = Mathf.Max(0f, bestFree - hull * 0.5f);
            float limit = Mathf.Max(top * 0.2f, Mathf.Sqrt(2f * braking * room));
            move.SpeedLimit = Min(move.SpeedLimit, limit);
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }

        private static float Min(float current, float limit)
            => float.IsInfinity(limit) ? current : current > 0f ? Mathf.Min(current, limit) : limit;
    }
}
