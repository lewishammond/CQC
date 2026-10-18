using System.Collections.Generic;

namespace Game.Player
{
    /// <summary>A team that scores as one, e.g. in Team Deathmatch. Every member shares the team's result.</summary>
    public interface ITeam : IScoreable
    {
        IReadOnlyList<IPlayer> Members { get; }
    }
}
