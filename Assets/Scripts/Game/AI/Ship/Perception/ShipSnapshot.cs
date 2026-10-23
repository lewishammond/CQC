using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// A ship (or anything <see cref="ITrackable"/>) as seen at one moment. Perception filters rewrite a target's
    /// snapshot, so it may be late or wrong on purpose; your own ship's snapshot is always the truth.
    /// </summary>
    public struct ShipSnapshot
    {
        public Vector2 Position;
        public Vector2 Velocity;
        /// <summary>Degrees about Z; 0 = nose along +Y.</summary>
        public float HeadingDegrees;
        /// <summary>Degrees per second, counter-clockwise positive.</summary>
        public float AngularVelocity;
        /// <summary>Game time the snapshot describes.</summary>
        public float Time;
        /// <summary>False for "nothing seen" (no target, or it is gone).</summary>
        public bool IsValid;

        /// <summary>Unit vector out of the nose.</summary>
        public Vector2 Forward
        {
            get
            {
                float radians = HeadingDegrees * Mathf.Deg2Rad;
                return new Vector2(-Mathf.Sin(radians), Mathf.Cos(radians));
            }
        }

        public static ShipSnapshot Capture(ITrackable trackable, float time)
        {
            if (trackable == null || !trackable.IsTrackable)
                return default;

            return new ShipSnapshot
            {
                Position = trackable.Position,
                Velocity = trackable.Velocity,
                HeadingDegrees = trackable.HeadingDegrees,
                AngularVelocity = trackable.AngularVelocity,
                Time = time,
                IsValid = true
            };
        }
    }
}
