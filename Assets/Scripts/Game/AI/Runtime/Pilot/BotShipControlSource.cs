using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>The ship's control source while a bot flies it: hands over whatever the pilot decided last.</summary>
    public sealed class BotShipControlSource : MonoBehaviour, IShipControlSource
    {
        private ShipControlFrame frame;

        public ShipControlFrame Frame => frame;

        public void Sample(ref ShipControlFrame target)
        {
            target.Move = frame.Move;
            target.Aim = frame.Aim;
            target.Held = frame.Held;
        }

        internal void Set(in ShipControlFrame next) => frame = next;

        internal void Clear() => frame = default;

        private void OnDisable() => frame = default;
    }
}
