namespace CQC.Game.GameModes.Modes.Rules
{
    public interface IMatchRule
    {
        public void Bind(MatchRuleContext ctx);
        public void Unbind(MatchRuleContext ctx);
    }
}
