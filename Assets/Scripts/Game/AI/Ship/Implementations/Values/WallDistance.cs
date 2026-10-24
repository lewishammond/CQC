using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using Unity.U2D.Physics;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Distance in metres from this ship to the nearest wall, felt for with a ring of raycasts (see
    /// <see cref="WallProbe"/>). Reads <see cref="NoWall"/> when nothing is that close. Drives Avoid Walls.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Self/Wall Distance", "Distance from us to the nearest wall.",
         Unit = "m", Min = 0f, Max = 20f)]
    public sealed class WallDistance : ShipValueProvider
    {
        private const float NoWall = 20f;
        private const int Feelers = 12;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            // The ship's own body (on the same object as the agent) is ignored so the feelers don't hit our hull.
            PhysicsPose pose = brain.Agent.GetCachedComponent<PhysicsPose>();
            PhysicsBody ownBody = pose != null ? pose.body : default;
            return WallProbe.NearestWall(pilot.Self.Position, NoWall, Feelers, ownBody);
        }
    }
}
