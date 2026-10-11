using System.Collections.Generic;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>Player-chosen values for <see cref="RuleSetting"/>s, keyed by <see cref="RuleSetting.Id"/>.</summary>
    public sealed class MatchRuleOverrides
    {
        private readonly Dictionary<string, float> m_Values = new();

        public int Count => m_Values.Count;

        public void Set(string settingId, float value) => m_Values[settingId] = value;

        public bool Remove(string settingId) => m_Values.Remove(settingId);

        public bool TryGet(string settingId, out float value) => m_Values.TryGetValue(settingId, out value);

        public void Clear() => m_Values.Clear();

        /// <summary>Replaces every value with those in <paramref name="other"/>.</summary>
        public void CopyFrom(MatchRuleOverrides other)
        {
            m_Values.Clear();
            if (other == null)
                return;
            foreach (var pair in other.m_Values)
                m_Values.Add(pair.Key, pair.Value);
        }

        public MatchRuleOverrides Clone()
        {
            var clone = new MatchRuleOverrides();
            foreach (var pair in m_Values)
                clone.m_Values.Add(pair.Key, pair.Value);
            return clone;
        }

        /// <summary>Writes the override for <paramref name="setting"/>, if any; otherwise it keeps its asset value.</summary>
        public void ApplyTo(RuleSetting setting)
        {
            if (setting != null && m_Values.TryGetValue(setting.Id, out float value))
                setting.Value = value;
        }
    }
}
