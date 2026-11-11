using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// One frame of ship controls, whoever is flying: a player's sticks or an AI pilot. Both sticks are world-space
    /// directions (twin-stick): <see cref="Move"/> is where to thrust, <see cref="Aim"/> is where the nose should point.
    /// </summary>
    public struct ShipControls
    {
        /// <summary>World-space thrust direction, magnitude 0..1.</summary>
        public Vector2 Move;

        /// <summary>World-space direction the nose turns towards. Zero = no aim input (the ship damps its spin).</summary>
        public Vector2 Aim;

        /// <summary>Primary fire held.</summary>
        public bool PrimaryFire;

        /// <summary>True on the frame the pilot asks for a sideways dash.</summary>
        public bool Dash;

        /// <summary>Side to dash: +1 = ship's right, -1 = left, 0 = from the move stick's sideways lean.</summary>
        public int DashSide;

        public static ShipControls None => default;
    }
}
