using CQC.Game.Ship;

namespace CQC.Game.AI.Ship
{
    /// <summary>A brain's chosen target as the pilot perceives it, after every perception filter has run.</summary>
    public interface IPerceivedTarget
    {
        /// <summary>The object the brain picked (its For Each target).</summary>
        UnityEngine.Object Source { get; }

        /// <summary>The live object behind <see cref="Source"/>; null when it is not trackable.</summary>
        ITrackable Trackable { get; }

        /// <summary>What the pilot believes about the target right now. Check <see cref="ShipSnapshot.IsValid"/>.</summary>
        ShipSnapshot Perceived { get; }

        /// <summary>The target's real state this tick, for filters and debugging; behaviours should use <see cref="Perceived"/>.</summary>
        ShipSnapshot Truth { get; }

        /// <summary>Game time this became the channel's target.</summary>
        float NoticedAt { get; }
    }
}
