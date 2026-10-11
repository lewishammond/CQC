using UnityEngine;

namespace Game.Player
{
    /// <summary>Anything that can have a score recorded against it, e.g. a player or a team.</summary>
    public interface IScoreable
    {
        /// <summary>Name shown next to this entry's score.</summary>
        string DisplayName { get; }

        /// <summary>Colour this entry's score is shown in.</summary>
        Color DisplayColor { get; }
    }
}
