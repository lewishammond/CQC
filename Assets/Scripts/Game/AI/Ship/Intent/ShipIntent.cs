using UnityEngine;

namespace CQC.Game.AI.Ship
{
    public enum MoveMode
    {
        /// <summary>No movement wanted; the stick is released.</summary>
        None,
        /// <summary>Fly to <see cref="MoveIntent.Point"/>.</summary>
        ToPoint,
        /// <summary>Fly at <see cref="MoveIntent.Velocity"/>.</summary>
        AtVelocity
    }

    /// <summary>Where a Move behaviour wants the ship to go. World space.</summary>
    public struct MoveIntent
    {
        public MoveMode Mode;
        public Vector2 Point;
        public Vector2 Velocity;
        /// <summary>Within this distance of <see cref="Point"/> counts as arrived.</summary>
        public float ArriveRadius;
        /// <summary>0 = drift there lazily, 1 = as fast as possible.</summary>
        public float Urgency;

        public bool IsSet => Mode != MoveMode.None;

        public void GoTo(Vector2 point, float urgency = 1f, float arriveRadius = 0f)
        {
            Mode = MoveMode.ToPoint;
            Point = point;
            Urgency = Mathf.Clamp01(urgency);
            ArriveRadius = Mathf.Max(0f, arriveRadius);
        }

        public void Fly(Vector2 velocity, float urgency = 1f)
        {
            Mode = MoveMode.AtVelocity;
            Velocity = velocity;
            Urgency = Mathf.Clamp01(urgency);
        }

        public void Clear() => this = default;
    }

    public enum FacingMode
    {
        /// <summary>No preference; the nose stops turning.</summary>
        None,
        /// <summary>Point along <see cref="FacingIntent.Direction"/>.</summary>
        Direction,
        /// <summary>Point at <see cref="FacingIntent.Point"/>.</summary>
        LookAt
    }

    /// <summary>Where a Facing behaviour wants the nose. World space.</summary>
    public struct FacingIntent
    {
        public FacingMode Mode;
        public Vector2 Direction;
        public Vector2 Point;
        /// <summary>Degrees off that still count as facing it.</summary>
        public float Tolerance;

        public bool IsSet => Mode != FacingMode.None;

        public void Face(Vector2 direction, float tolerance = 0f)
        {
            Mode = FacingMode.Direction;
            Direction = direction;
            Tolerance = Mathf.Max(0f, tolerance);
        }

        public void LookAt(Vector2 point, float tolerance = 0f)
        {
            Mode = FacingMode.LookAt;
            Point = point;
            Tolerance = Mathf.Max(0f, tolerance);
        }

        /// <summary>The wanted direction as seen from <paramref name="from"/>; zero when unset.</summary>
        public Vector2 DirectionFrom(Vector2 from) => Mode switch
        {
            FacingMode.Direction => Direction,
            FacingMode.LookAt => Point - from,
            _ => Vector2.zero
        };

        public void Clear() => this = default;
    }

    /// <summary>Whether a Trigger behaviour wants to shoot.</summary>
    public struct TriggerIntent
    {
        public bool WantsFire;
        /// <summary>Degrees of aim error the behaviour accepts; later stages may hold fire beyond it.</summary>
        public float MaxAimError;

        public bool IsSet => WantsFire;

        public void Fire(float maxAimError = 180f)
        {
            WantsFire = true;
            MaxAimError = Mathf.Max(0f, maxAimError);
        }

        public void Hold() => this = default;
    }

    /// <summary>Everything the pilot wants this tick, before it becomes stick input.</summary>
    public struct ShipIntent
    {
        public MoveIntent Move;
        public FacingIntent Facing;
        public TriggerIntent Trigger;
    }
}
