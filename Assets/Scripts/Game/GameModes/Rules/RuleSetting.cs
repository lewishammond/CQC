using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>How a <see cref="RuleSetting"/>'s value is stepped and shown.</summary>
    public enum RuleSettingKind
    {
        /// <summary>Whole number, e.g. a kill limit.</summary>
        Integer,
        /// <summary>Number with decimals, e.g. a damage multiplier.</summary>
        Decimal,
        /// <summary>Seconds, shown as MM:SS.</summary>
        Time,
        /// <summary>One of a fixed set of named choices (an enum); the value is the choice index.</summary>
        Choice
    }

    /// <summary>
    /// One player-changeable value on an <see cref="IModifiableRule"/>. Menus list these generically: they step
    /// <see cref="Value"/> by <see cref="Step"/>, show it per <see cref="Kind"/>, and store it in
    /// <see cref="MatchRuleOverrides"/> under <see cref="Id"/>. Built with the static factories; the value lives on
    /// the rule and is read and written through the accessors given here.
    /// </summary>
    public sealed class RuleSetting
    {
        private readonly Func<float> m_Get;
        private readonly Action<float> m_Set;
        private Func<bool> m_GetUnlimited;
        private Action<bool> m_SetUnlimited;

        /// <summary>Stable key for <see cref="MatchRuleOverrides"/>; never shown or localised.</summary>
        public string Id { get; }
        public LocalizedString Label { get; }
        public RuleSettingKind Kind { get; }
        public float Min { get; }
        public float Max { get; }
        public float Step { get; }
        /// <summary>Choice names in index order; empty unless <see cref="Kind"/> is <see cref="RuleSettingKind.Choice"/>.</summary>
        public IReadOnlyList<LocalizedString> Choices { get; }
        /// <summary>True when the value can step past <see cref="Max"/> to unlimited (<see cref="float.PositiveInfinity"/>).</summary>
        public bool AllowsUnlimited => m_GetUnlimited != null;
        /// <summary>Settings sharing a group can't all be unlimited at once (e.g. a match needs some way to end). Null for none.</summary>
        public string LimitGroup { get; private set; }
        /// <summary>The settings in <see cref="LimitGroup"/>, this one included; linked by <see cref="RuleStore"/>.</summary>
        internal IReadOnlyList<RuleSetting> Group { get; set; }

        /// <summary>Shown instead of the number when the value is 0 (e.g. "Instant"); null shows the number.</summary>
        public LocalizedString ZeroLabel { get; private set; }

        public bool IsUnlimited => m_GetUnlimited != null && m_GetUnlimited();

        /// <summary>True when stepping to unlimited would leave another setting in the group limited.</summary>
        public bool CanBeUnlimited
        {
            get
            {
                if (!AllowsUnlimited)
                    return false;
                if (Group == null)
                    return true;
                foreach (RuleSetting other in Group)
                {
                    if (other != this && !other.IsUnlimited)
                        return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Lets the value step past <see cref="Max"/> to unlimited. The rule keeps its own flag through
        /// <paramref name="getUnlimited"/>/<paramref name="setUnlimited"/>; the numeric value is kept for when it's limited again.
        /// </summary>
        public RuleSetting WithUnlimited(Func<bool> getUnlimited, Action<bool> setUnlimited, string limitGroup = null)
        {
            if (Kind == RuleSettingKind.Choice)
                throw new InvalidOperationException("Choice settings can't be unlimited.");
            m_GetUnlimited = getUnlimited ?? throw new ArgumentNullException(nameof(getUnlimited));
            m_SetUnlimited = setUnlimited ?? throw new ArgumentNullException(nameof(setUnlimited));
            LimitGroup = limitGroup;
            return this;
        }

        /// <summary>Names the value 0, e.g. "Instant" for a wait of no time. Not for choices, which name every value.</summary>
        public RuleSetting WithZeroLabel(LocalizedString zeroLabel)
        {
            if (Kind == RuleSettingKind.Choice)
                throw new InvalidOperationException("Choice settings already name every value.");
            ZeroLabel = zeroLabel;
            return this;
        }

        private RuleSetting(string id, LocalizedString label, RuleSettingKind kind, float min, float max, float step,
            IReadOnlyList<LocalizedString> choices, Func<float> get, Action<float> set)
        {
            if (string.IsNullOrEmpty(id))
                throw new ArgumentException("A rule setting needs an ID.", nameof(id));

            Id = id;
            Label = label;
            Kind = kind;
            Min = Mathf.Min(min, max);
            Max = Mathf.Max(min, max);
            Step = step > 0f ? step : 1f;
            Choices = choices ?? Array.Empty<LocalizedString>();
            m_Get = get ?? throw new ArgumentNullException(nameof(get));
            m_Set = set ?? throw new ArgumentNullException(nameof(set));
        }

        /// <summary>The current value, clamped to [<see cref="Min"/>, <see cref="Max"/>] and rounded for whole-number kinds when set.</summary>
        public float Value
        {
            get => IsUnlimited ? float.PositiveInfinity : m_Get();
            set
            {
                if (float.IsPositiveInfinity(value) && AllowsUnlimited) {
                    m_SetUnlimited(true);
                    return;
                }
                m_SetUnlimited?.Invoke(false);
                m_Set(Sanitize(value));
            }
        }

        // Choices wrap, so they can always step while there is more than one.
        public bool CanDecrease => Kind == RuleSettingKind.Choice ? Choices.Count > 1 : IsUnlimited || Value > Min;
        public bool CanIncrease => Kind == RuleSettingKind.Choice
            ? Choices.Count > 1
            : !IsUnlimited && (Value < Max || CanBeUnlimited);

        /// <summary>Moves the value <paramref name="direction"/> steps (choices wrap). Returns false if it didn't change.</summary>
        public bool StepBy(int direction)
        {
            float current = Value;
            float next;
            if (Kind == RuleSettingKind.Choice && Choices.Count > 0) {
                int count = Choices.Count;
                next = (((int)current + direction) % count + count) % count;
            } else if (IsUnlimited) {
                // Left from unlimited comes back to the largest limit.
                if (direction >= 0)
                    return false;
                Value = Max;
                return true;
            } else if (direction > 0 && current >= Max) {
                if (!CanBeUnlimited)
                    return false;
                Value = float.PositiveInfinity;
                return true;
            } else {
                next = Sanitize(current + direction * Step);
            }

            if (Mathf.Approximately(next, current))
                return false;
            Value = next;
            return true;
        }

        private float Sanitize(float value)
        {
            value = Mathf.Clamp(value, Min, Max);
            return Kind is RuleSettingKind.Decimal ? value : Mathf.Round(value);
        }

        public static RuleSetting Integer(string id, LocalizedString label, int min, int max, int step,
            Func<int> get, Action<int> set)
            => new(id, label, RuleSettingKind.Integer, min, max, step, null, () => get(), v => set(Mathf.RoundToInt(v)));

        public static RuleSetting Decimal(string id, LocalizedString label, float min, float max, float step,
            Func<float> get, Action<float> set)
            => new(id, label, RuleSettingKind.Decimal, min, max, step, null, get, set);

        /// <summary>A duration in whole seconds, shown as MM:SS.</summary>
        public static RuleSetting Time(string id, LocalizedString label, float minSeconds, float maxSeconds, float stepSeconds,
            Func<float> getSeconds, Action<float> setSeconds)
            => new(id, label, RuleSettingKind.Time, minSeconds, maxSeconds, stepSeconds, null, getSeconds, setSeconds);

        /// <summary>
        /// An enum choice. <paramref name="choiceNames"/> names each value of <typeparamref name="TEnum"/> in declaration
        /// order; values without a name are shown blank.
        /// </summary>
        public static RuleSetting Choice<TEnum>(string id, LocalizedString label, IReadOnlyList<LocalizedString> choiceNames,
            Func<TEnum> get, Action<TEnum> set)
            where TEnum : struct, Enum
        {
            var values = (TEnum[])Enum.GetValues(typeof(TEnum));
            var names = new LocalizedString[values.Length];
            for (int i = 0; i < names.Length; i++)
                names[i] = choiceNames != null && i < choiceNames.Count ? choiceNames[i] : null;

            return new RuleSetting(id, label, RuleSettingKind.Choice, 0, values.Length - 1, 1, names,
                () => Mathf.Max(0, Array.IndexOf(values, get())),
                v => set(values[Mathf.Clamp(Mathf.RoundToInt(v), 0, values.Length - 1)]));
        }
    }
}
