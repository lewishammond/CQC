using System.Collections.Generic;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// A rule with values players can change before a match (time limit, kill limit, ...). Menus find these on the
    /// chosen mode's implementation, list each <see cref="RuleSetting"/>, store choices in
    /// <see cref="MatchRuleOverrides"/>, and the mode's runtime instance applies them before binding. Adding or
    /// changing a rule never needs menu changes.
    /// </summary>
    public interface IModifiableRule : IMatchRule
    {
        /// <summary>Adds this rule's settings to <paramref name="results"/>, in display order.</summary>
        public void GetSettings(List<RuleSetting> results);
    }
}
