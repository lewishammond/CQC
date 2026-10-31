using System.Collections.Generic;

namespace Game.Player
{
    /// <summary>A team that scores as one, e.g. in Team Deathmatch. Every member shares the team's result.</summary>
    public interface ITeam : IScoreable
    {
        /// <summary>Everyone on the team: players and bots.</summary>
        IReadOnlyList<IScoreable> Members { get; }
    }
}
