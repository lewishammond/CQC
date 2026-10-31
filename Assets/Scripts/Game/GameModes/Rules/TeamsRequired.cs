using System;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// Marks a game mode as played in two teams. Add it to a mode implementation's rules and that mode becomes a team
    /// mode: the host assigns teams on Bot Setup, ships wear team colours, start at their team's spawners, score for the
    /// team, and the HUD and results show teams. Without it a mode is free-for-all.
    /// </summary>
    [Serializable]
    public sealed class TeamsRequired : IMatchRule
    {
        public void Bind(MatchRuleContext ctx)
        {
        }

        public void Unbind(MatchRuleContext ctx)
        {
        }
    }
}
