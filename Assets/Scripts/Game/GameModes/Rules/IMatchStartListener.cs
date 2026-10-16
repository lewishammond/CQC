namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>A rule that needs to know when play actually begins, after the match intro, rather than at bind time.</summary>
    public interface IMatchStartListener
    {
        public void OnMatchStarted(MatchRuleContext ctx);
    }
}
