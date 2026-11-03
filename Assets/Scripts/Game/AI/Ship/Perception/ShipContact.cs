using CQC.Game.Ship;
using CQC.Game.Teams;
using Unity.U2D.Physics;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// One thing a pilot knows about: what it is, and where and when it was last seen. Identity is fixed; the rest is
    /// rewritten by each scan (copy out of the list, change, write back).
    /// </summary>
    public struct ShipContact
    {
        public ShipContact(UnityEngine.Object source, ITrackable trackable, PhysicsBody body)
        {
            Source = source;
            Trackable = trackable;
            Body = body;
            LastSeen = default;
            IsVisible = false;
            FirstSeenTime = 0f;
            LastSeenTime = 0f;
            Team = TeamId.None;
            IsTeammate = false;
            GuessAheadSeconds = 0f;
        }

        /// <summary>The object a Targets node lists for it; matched against <c>brain.Target</c>.</summary>
        public UnityEngine.Object Source { get; }

        /// <summary>The live object behind <see cref="Source"/>.</summary>
        public ITrackable Trackable { get; }

        /// <summary>Its physics body, looked up once when first noticed; sensors ignore it in line-of-sight casts.</summary>
        public PhysicsBody Body { get; }

        /// <summary>Where it was at <see cref="LastSeenTime"/>; not where it is now.</summary>
        public ShipSnapshot LastSeen;

        /// <summary>True when the latest scan saw it.</summary>
        public bool IsVisible;

        /// <summary>Game time it was first noticed.</summary>
        public float FirstSeenTime;

        /// <summary>Game time it was last seen.</summary>
        public float LastSeenTime;

        /// <summary>Its team in team modes; <see cref="TeamId.None"/> otherwise.</summary>
        public TeamId Team;

        /// <summary>True when it is on this AI's team (never in free-for-all).</summary>
        public bool IsTeammate;

        /// <summary>How many seconds past <see cref="LastSeenTime"/> the pilot keeps guessing where it went.</summary>
        public float GuessAheadSeconds;

        /// <summary>
        /// Where it probably is at <paramref name="time"/>: <see cref="LastSeen"/> carried along its last velocity for up
        /// to <see cref="GuessAheadSeconds"/>, then left there (people remember which way you went, not your exact path).
        /// </summary>
        public ShipSnapshot EstimateAt(float time)
        {
            ShipSnapshot estimate = LastSeen;
            if (!estimate.IsValid)
                return estimate;
            float guess = UnityEngine.Mathf.Clamp(time - LastSeenTime, 0f, GuessAheadSeconds);
            estimate.Position += estimate.Velocity * guess;
            estimate.HeadingDegrees += estimate.AngularVelocity * guess;
            estimate.AngularVelocity = 0f;
            estimate.Time = LastSeen.Time + guess;
            return estimate;
        }
    }
}
