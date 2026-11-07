using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Distance in metres from this ship to the wall it would hit, read as <see cref="NoWall"/> when nothing is that
    /// close. Drives Avoid Walls.
    /// <list type="bullet">
    /// <item><b>Along Travel</b> (default): one hull-sized cast along the current velocity, looking
    /// <see cref="LookSeconds"/> ahead. A ship flying calmly past rocks, or drifting slowly, reads no wall, so Avoid
    /// Walls stays an emergency and navigation does the routing. Small rocks don't count (navigation brushes past them),
    /// nor do ships (they are not walls; drifting rocks still are).</item>
    /// <item><b>Nearest</b>: the nearest anything in a ring of raycasts (see <see cref="WallProbe"/>). Every rock nearby
    /// counts, which makes ships shy of asteroid fields.</item>
    /// </list>
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Self/Wall Distance", "Distance from us to the wall we would hit.",
         Unit = "m", Min = 0f, Max = 20f)]
    public sealed class WallDistance : ShipValueProvider
    {
        public enum WallSense
        {
            AlongTravel,
            Nearest,
        }

        private const float NoWall = 20f;
        private const int Feelers = 12;

        [Tooltip("Along Travel: the wall in our path. Nearest: the closest wall in any direction.")]
        public WallSense Sense = WallSense.AlongTravel;

        [Tooltip("Along Travel: seconds of travel to look ahead.")]
        [Min(0.1f)] public float LookSeconds = 0.8f;

        [Tooltip("Along Travel: radius of the hull swept ahead, in metres.")]
        [Min(0.1f)] public float HullRadius = 0.6f;

        [Tooltip("Along Travel: fixed rocks no bigger than this radius (metres) are ignored.")]
        [Min(0f)] public float IgnoreSmallerThan = 0.6f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            // The ship's own body (on the same object as the agent) is ignored so the feelers don't hit our hull.
            PhysicsPose pose = brain.Agent.GetCachedComponent<PhysicsPose>();
            PhysicsBody ownBody = pose != null ? pose.body : default;
            if (Sense == WallSense.Nearest)
                return WallProbe.NearestWall(pilot.Self.Position, NoWall, Feelers, ownBody);

            Vector2 velocity = pilot.Self.Velocity;
            float look = Mathf.Min(NoWall, velocity.magnitude * LookSeconds);
            float raw = NoWall;
            if (look >= 0.5f)
            {
                float clear = WallProbe.ClearAlongTravel(pilot.Self.Position, velocity, HullRadius, look, IgnoreSmallerThan, ownBody);
                if (clear < look)
                    raw = clear;
            }
            // Escaping turns the velocity away, so the cast misses next tick: hold the reading so the escape finishes.
            return WallReadingHold.Apply(raw, NoWall, brain.Time, WallReadingHold.For(brain.Agent));
        }
    }
}
