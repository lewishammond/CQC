using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// A game mode's rules: the serialized list, lookups, player settings and overrides, required-rule enforcement
    /// (<see cref="RequireMatchRuleAttribute"/>), and binding to a match. Owned by the game-mode implementation, which
    /// delegates to it.
    /// </summary>
    [Serializable]
    public sealed class RuleStore
    {
        [SerializeReference, MatchRulePicker] private List<IMatchRule> rules = new();

        [NonSerialized] private MatchRuleContext m_BoundContext;

        /// <summary>The bound match's context; null outside a match.</summary>
        public MatchRuleContext BoundContext => m_BoundContext;
        public bool IsBound => m_BoundContext != null;
        public IReadOnlyList<IMatchRule> Rules => rules;

        /// <summary>The first rule of type <typeparamref name="T"/>; throws if absent. Use for [RequireMatchRule] rules.</summary>
        public T Get<T>() where T : class, IMatchRule
        {
            if (TryGet(out T rule))
                return rule;

            throw new InvalidOperationException($"Missing required rule {typeof(T).Name}.");
        }

        public bool TryGet<T>(out T rule) where T : class, IMatchRule
        {
            foreach (IMatchRule candidate in rules)
            {
                if (candidate is T typed)
                {
                    rule = typed;
                    return true;
                }
            }

            rule = null;
            return false;
        }

        /// <summary>Fills <paramref name="results"/> with every player-changeable setting, in rule order.</summary>
        public void GetSettings(List<RuleSetting> results)
        {
            results.Clear();
            foreach (IMatchRule rule in rules)
            {
                if (rule is IModifiableRule modifiable)
                    modifiable.GetSettings(results);
            }
            LinkLimitGroups(results);
        }

        // Settings sharing a LimitGroup see each other, so none can step to unlimited while the rest already are.
        private static void LinkLimitGroups(List<RuleSetting> settings)
        {
            foreach (RuleSetting setting in settings)
            {
                if (setting.LimitGroup == null || setting.Group != null)
                    continue;
                var group = new List<RuleSetting>();
                foreach (RuleSetting other in settings)
                {
                    if (other.LimitGroup == setting.LimitGroup)
                    {
                        group.Add(other);
                        other.Group = group;
                    }
                }
            }
        }

        /// <summary>Writes player-chosen values into the rules. Only before binding.</summary>
        public void ApplyOverrides(MatchRuleOverrides overrides)
        {
            if (IsBound)
                throw new InvalidOperationException("Rule overrides must be applied before the match starts.");
            if (overrides == null || overrides.Count == 0)
                return;

            var settings = new List<RuleSetting>();
            GetSettings(settings);
            foreach (RuleSetting setting in settings)
                overrides.ApplyTo(setting);

            // Overrides saved against another mode could leave a whole group unlimited; limit its first setting again.
            foreach (RuleSetting setting in settings)
            {
                if (setting.Group == null || setting.Group[0] != setting)
                    continue;
                bool allUnlimited = true;
                foreach (RuleSetting member in setting.Group)
                    allUnlimited &= member.IsUnlimited;
                if (allUnlimited)
                    setting.Value = setting.Max;
            }
        }

        /// <summary>Adds any rule <paramref name="ownerType"/> requires but lacks. Call from the owner's OnValidate.</summary>
        public void AddMissingRequired(Type ownerType)
        {
            rules ??= new List<IMatchRule>();
            foreach (RequireMatchRuleAttribute required in Required(ownerType))
            {
                if (!Has(required.RuleType))
                    rules.Add((IMatchRule)Activator.CreateInstance(required.RuleType));
            }
        }

        /// <summary>Binds every rule to <paramref name="ctx"/>; throws if a rule <paramref name="ownerType"/> requires is missing.</summary>
        public void Bind(MatchRuleContext ctx, Type ownerType)
        {
            if (ctx == null)
                throw new ArgumentNullException(nameof(ctx));
            if (IsBound)
                throw new InvalidOperationException("Rules are already bound.");

            foreach (RequireMatchRuleAttribute required in Required(ownerType))
            {
                if (!Has(required.RuleType))
                    throw new InvalidOperationException($"{ownerType.Name} is missing required rule {required.RuleType.Name}.");
            }

            m_BoundContext = ctx;
            foreach (IMatchRule rule in rules)
                rule?.Bind(ctx);
        }

        /// <summary>Tells every <see cref="IMatchStartListener"/> rule that play has begun. Only while bound.</summary>
        public void NotifyMatchStarted()
        {
            if (!IsBound)
                throw new InvalidOperationException("Rules must be bound before the match starts.");

            foreach (IMatchRule rule in rules)
            {
                if (rule is IMatchStartListener listener)
                    listener.OnMatchStarted(m_BoundContext);
            }
        }

        public void Unbind()
        {
            if (!IsBound)
                return;

            // Unbind in reverse so rules that depend on earlier ones tear down first.
            for (int i = rules.Count - 1; i >= 0; i--)
                rules[i]?.Unbind(m_BoundContext);

            m_BoundContext = null;
        }

        private bool Has(Type ruleType)
        {
            foreach (IMatchRule rule in rules)
            {
                if (rule != null && ruleType.IsInstanceOfType(rule))
                    return true;
            }

            return false;
        }

        private static object[] Required(Type ownerType)
            => ownerType.GetCustomAttributes(typeof(RequireMatchRuleAttribute), true);
    }
}
