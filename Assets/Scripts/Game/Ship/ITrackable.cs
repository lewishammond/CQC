using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>Something that can be watched and chased: where it is, where it's going and which way it faces.</summary>
    public interface ITrackable
    {
        /// <summary>False once the thing is gone (destroyed, despawned, no physics body).</summary>
        bool IsTrackable { get; }

        Vector2 Position { get; }

        /// <summary>World velocity in units per second.</summary>
        Vector2 Velocity { get; }

        /// <summary>Rotation in degrees about Z; 0 = nose along +Y.</summary>
        float HeadingDegrees { get; }

        /// <summary>Spin in degrees per second, counter-clockwise positive.</summary>
        float AngularVelocity { get; }
    }
}
