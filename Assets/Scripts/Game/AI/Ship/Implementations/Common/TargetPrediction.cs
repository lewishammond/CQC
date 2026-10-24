using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Questions behaviours ask about a target ship: where it will be, how long to reach it, whether we are in front
    /// of its guns. Pass the target as the pilot perceives it (<c>ctx.Target.Perceived</c>).
    /// </summary>
    public static class TargetPrediction
    {
        /// <summary>Where the target will be in <paramref name="seconds"/> if it keeps its current velocity.</summary>
        public static Vector2 PositionIn(in ShipSnapshot target, float seconds) =>
            target.Position + target.Velocity * seconds;

        /// <summary>
        /// Roughly how long we need to reach the target flying at <paramref name="ourSpeed"/>: its distance over our
        /// speed, capped at <paramref name="maxSeconds"/>. Good enough for lead pursuit without solving the exact
        /// intercept.
        /// </summary>
        public static float SecondsToReach(Vector2 from, in ShipSnapshot target, float ourSpeed, float maxSeconds)
        {
            float distance = Vector2.Distance(from, target.Position);
            return Mathf.Min(maxSeconds, distance / Mathf.Max(1f, ourSpeed));
        }

        /// <summary>Where to fly to meet the target: its position after the time we need to get there.</summary>
        public static Vector2 InterceptPoint(Vector2 from, in ShipSnapshot target, float ourSpeed, float maxLeadSeconds) =>
            PositionIn(in target, SecondsToReach(from, in target, ourSpeed, maxLeadSeconds));

        /// <summary>Degrees between the target's nose and the direction to <paramref name="point"/>: 0 = it points right at it, 180 = directly away.</summary>
        public static float AngleOffNose(in ShipSnapshot target, Vector2 point) =>
            Vector2.Angle(target.Forward, point - target.Position);

        /// <summary>True when <paramref name="point"/> is within <paramref name="halfAngle"/> degrees of the target's nose.</summary>
        public static bool IsInGunArc(in ShipSnapshot target, Vector2 point, float halfAngle) =>
            AngleOffNose(in target, point) < halfAngle;

        /// <summary>The spot <paramref name="distance"/> metres behind the target's tail.</summary>
        public static Vector2 TailPoint(in ShipSnapshot target, float distance) =>
            target.Position - target.Forward * distance;

        /// <summary>+1 when <paramref name="point"/> is on the target's left, -1 on its right.</summary>
        public static float SideSign(in ShipSnapshot target, Vector2 point) =>
            Steering.SideSign(target.Forward, point - target.Position);
    }
}
