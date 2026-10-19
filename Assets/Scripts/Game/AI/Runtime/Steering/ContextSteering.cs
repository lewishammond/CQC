using System;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// Picks a safe direction close to the one the bot wants (context steering): every whisker direction gets an
    /// interest (how well it matches the wish) and a danger (walls and ships in the way); the best interest that isn't
    /// dangerous wins. Pure and allocation-free.
    /// </summary>
    public static class ContextSteering
    {
        /// <summary>Ships closer than this (edge to edge) are steered around.</summary>
        public const float ShipAvoidanceDistance = 3f;

        public struct Input
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public float Radius;
            /// <summary>Wanted direction (unit) and speed.</summary>
            public Vector2 DesiredDirection;
            public float DesiredSpeed;
            /// <summary>Seconds ahead to look for walls.</summary>
            public float Lookahead;
            public int SelfId;
        }

        /// <summary>Returns the direction to fly (unit) and a speed scale 0..1 for how cramped it is.</summary>
        public static Vector2 Solve(in Input input, SteeringSensor sensor, ReadOnlySpan<AgentData> agents,
            out float speedScale)
        {
            speedScale = 1f;
            if (input.DesiredSpeed <= 0.001f || input.DesiredDirection.sqrMagnitude < 0.0001f)
                return Vector2.zero;

            const int n = SteeringSensor.Directions;
            Span<float> danger = stackalloc float[n];
            float needed = Mathf.Max(input.Radius * 3f, input.Velocity.magnitude * input.Lookahead + input.Radius * 2f);
            for (int i = 0; i < n; i++) {
                float free = sensor.FreeDistance(i);
                danger[i] = Mathf.Clamp01((needed - free) / needed);
            }

            for (int a = 0; a < agents.Length; a++) {
                ref readonly var other = ref agents[a];
                if (other.Id == input.SelfId || !other.Alive)
                    continue;
                var offset = other.Position - input.Position;
                float gap = offset.magnitude - other.Radius - input.Radius;
                if (gap > ShipAvoidanceDistance)
                    continue;
                float closeness = Mathf.Clamp01(1f - gap / ShipAvoidanceDistance);
                var toOther = offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector2.up;
                for (int i = 0; i < n; i++) {
                    float facing = Vector2.Dot(SteeringSensor.Direction(i), toOther);
                    if (facing > 0f)
                        danger[i] = Mathf.Max(danger[i], closeness * facing * facing);
                }
            }

            // Ships are wide: a whisker next to a blocked one is risky too.
            Span<float> spread = stackalloc float[n];
            for (int i = 0; i < n; i++)
                spread[i] = Mathf.Max(danger[i], 0.6f * Mathf.Max(danger[(i + 1) % n], danger[(i + n - 1) % n]));

            var desired = input.DesiredDirection.normalized;
            float desiredDanger = DangerAlong(desired, spread);
            if (desiredDanger < 0.05f)
                return desired;

            int best = -1;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < n; i++) {
                float interest = 0.5f + 0.5f * Vector2.Dot(SteeringSensor.Direction(i), desired);
                float score = interest * (1f - spread[i]) - spread[i];
                if (score > bestScore) {
                    bestScore = score;
                    best = i;
                }
            }

            speedScale = Mathf.Lerp(1f, 0.35f, spread[best]);
            return SteeringSensor.Direction(best);
        }

        private static float DangerAlong(Vector2 direction, ReadOnlySpan<float> danger)
        {
            int n = danger.Length;
            float angle = Mathf.Atan2(direction.y, direction.x);
            if (angle < 0f)
                angle += 2f * Mathf.PI;
            float position = angle / (2f * Mathf.PI) * n;
            int index = (int)position % n;
            float t = position - Mathf.Floor(position);
            return Mathf.Lerp(danger[index], danger[(index + 1) % n], t);
        }
    }

    /// <summary>
    /// Finds the next point to fly towards on the way to a goal. The default flies straight; a path-finding navigator
    /// can plug in here later without touching actions or steering.
    /// </summary>
    public interface INavigator
    {
        Vector2 NextWaypoint(Vector2 from, Vector2 goal);
    }

    public sealed class DirectNavigator : INavigator
    {
        public Vector2 NextWaypoint(Vector2 from, Vector2 goal) => goal;
    }
}
