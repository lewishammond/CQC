using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Distance in metres from this ship to the nearest wall. Drives Avoid Walls, so until it is implemented it reads
    /// <see cref="NoWall"/> (nothing nearby) and Avoid Walls never wins.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Self/Wall Distance", "Distance from us to the nearest wall.",
         Unit = "m", Min = 0f, Max = 20f)]
    public sealed class WallDistance : ShipValueProvider
    {
        private const float NoWall = 20f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            return NoWall;
        }
    }
}
