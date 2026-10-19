using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Everything a pilot tells the ship in one frame: the same for a human on a controller and a bot. Both sticks are
    /// world-space XY directions with magnitude up to 1.
    /// </summary>
    public struct ShipControlFrame
    {
        /// <summary>Thrust direction (left stick / WASD).</summary>
        public Vector2 Move;
        /// <summary>Where the nose should point (right stick / arrows). Zero means "no aim": the ship holds its heading.</summary>
        public Vector2 Aim;
        /// <summary>Buttons held at the end of the frame, one bit per <see cref="ShipButton.Mask"/>.</summary>
        public uint Held;
        /// <summary>Presses that started and may already have ended within the frame (a quick tap).</summary>
        public uint Pressed;
        /// <summary>Releases within the frame, including the end of a quick tap.</summary>
        public uint Released;

        public readonly bool IsHeld(ShipButton button) => (Held & button.Mask) != 0;

        public void SetHeld(ShipButton button, bool held)
        {
            if (held)
                Held |= button.Mask;
            else
                Held &= ~button.Mask;
        }
    }

    /// <summary>Where a ship's controls come from: a player's input devices, a bot, a script or a test.</summary>
    public interface IShipControlSource
    {
        /// <summary>Fills <paramref name="frame"/> (cleared beforehand) with this frame's controls.</summary>
        void Sample(ref ShipControlFrame frame);
    }
}
