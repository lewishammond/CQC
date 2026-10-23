using System;

namespace CQC.Game.AI.Utility.Attributes
{
    /// <summary>Exposes a <see cref="Utility"/> subclass as a node in the Utility AI graph under <see cref="Path"/>.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class UtilityAttribute : UtilityGraphTypeAttribute
    {
        public UtilityAttribute(string path, string tooltip = null) : base(path, tooltip)
        {
        }
    }

    /// <summary>
    /// Lists the Value classes a <see cref="Utility"/>'s <c>Combine</c> reads by type (<c>inputs.Score&lt;Health&gt;()</c>).
    /// The graph warns when one of them isn't wired into the utility.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true)]
    public sealed class UtilityUsesInputsAttribute : Attribute
    {
        public UtilityUsesInputsAttribute(params Type[] types) => Types = types ?? Type.EmptyTypes;

        public Type[] Types { get; }
    }

    /// <summary>Exposes an <see cref="IUtilityValueProvider"/> as a Value node under <see cref="Path"/>.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class UtilityValueProviderAttribute : UtilityGraphTypeAttribute
    {
        public UtilityValueProviderAttribute(string path, string tooltip = null) : base(path, tooltip)
        {
        }

        /// <summary>
        /// False hides the curve: the node's value is used as the score directly (clamped to 0..1). Use it for
        /// values that already are scores, such as a 0..1 aggression slider.
        /// </summary>
        public bool UseCurve { get; set; } = true;

        /// <summary>Unit of the raw value, shown on the curve's X axis and in the node header, e.g. "m/s".</summary>
        public string Unit { get; set; }

        /// <summary>Lowest raw value a new node's curve covers (its X axis start). Editable per node.</summary>
        public float Min { get; set; }

        /// <summary>Highest raw value a new node's curve covers (its X axis end). Editable per node.</summary>
        public float Max { get; set; } = 1f;
    }

    /// <summary>Exposes an <see cref="IPrecondition"/> as a Precondition node under <see cref="Path"/>.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class UtilityPreconditionAttribute : UtilityGraphTypeAttribute
    {
        public UtilityPreconditionAttribute(string path, string tooltip = null) : base(path, tooltip)
        {
        }
    }

    /// <summary>Exposes an <see cref="IUtilityTargetSource"/> as a Targets node under <see cref="Path"/>.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class UtilityTargetSourceAttribute : UtilityGraphTypeAttribute
    {
        public UtilityTargetSourceAttribute(string path, string tooltip = null) : base(path, tooltip)
        {
        }
    }

    public abstract class UtilityGraphTypeAttribute : Attribute
    {
        /// <summary>Menu path in the graph's node search, e.g. "Ship/Speed". The last part is the node title.</summary>
        public string Path { get; }
        public string Tooltip { get; }

        protected UtilityGraphTypeAttribute(string path, string tooltip)
        {
            Path = path;
            Tooltip = tooltip;
        }

        /// <summary>The last segment of <see cref="Path"/>, or <paramref name="fallback"/>.</summary>
        public string Title(string fallback)
        {
            if (string.IsNullOrWhiteSpace(Path))
                return fallback;
            string path = Path.Trim('/');
            int split = path.LastIndexOf('/');
            return split >= 0 ? path.Substring(split + 1) : path;
        }
    }
}
