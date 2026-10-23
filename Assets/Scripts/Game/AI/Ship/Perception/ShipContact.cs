using CQC.Game.Ship;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// One thing a pilot knows about: what it is, and where and when it was last seen. Identity is fixed; the rest is
    /// rewritten by each scan (copy out of the list, change, write back).
    /// </summary>
    public struct ShipContact
    {
        public ShipContact(UnityEngine.Object source, ITrackable trackable)
        {
            Source = source;
            Trackable = trackable;
            LastSeen = default;
            IsVisible = false;
            FirstSeenTime = 0f;
            LastSeenTime = 0f;
        }

        /// <summary>The object a Targets node lists for it; matched against <c>brain.Target</c>.</summary>
        public UnityEngine.Object Source { get; }

        /// <summary>The live object behind <see cref="Source"/>.</summary>
        public ITrackable Trackable { get; }

        /// <summary>Where it was at <see cref="LastSeenTime"/>; not where it is now.</summary>
        public ShipSnapshot LastSeen;

        /// <summary>True when the latest scan saw it.</summary>
        public bool IsVisible;

        /// <summary>Game time it was first noticed.</summary>
        public float FirstSeenTime;

        /// <summary>Game time it was last seen.</summary>
        public float LastSeenTime;
    }
}
