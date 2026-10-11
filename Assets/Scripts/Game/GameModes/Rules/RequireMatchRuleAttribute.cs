using System;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// Forces a game-mode implementation to always carry a rule of <see cref="RuleType"/>. The rule is added in the
    /// editor if missing, and binding fails if it is still absent. Read it with <c>GetRule&lt;T&gt;()</c>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
    public sealed class RequireMatchRuleAttribute : Attribute
    {
        public Type RuleType { get; }

        public RequireMatchRuleAttribute(Type ruleType)
        {
            if (ruleType == null)
                throw new ArgumentNullException(nameof(ruleType));
            if (!typeof(IMatchRule).IsAssignableFrom(ruleType) || ruleType.IsAbstract)
                throw new ArgumentException($"{ruleType.Name} must be a concrete {nameof(IMatchRule)}.", nameof(ruleType));

            RuleType = ruleType;
        }
    }
}
