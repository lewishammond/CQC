using System;

namespace CQC.Game.AI.Utility
{
    /// <summary>Exposes an <see cref="IUtilityValueProvider"/> in the Utility AI graph under <see cref="Path"/>.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class UtilityValueProviderAttribute : UtilityGraphTypeAttribute
    {
        public UtilityValueProviderAttribute(string path, string tooltip = null) : base(path, tooltip)
        {
        }
    }

    /// <summary>Exposes an <see cref="IPrecondition"/> in the Utility AI graph under <see cref="Path"/>.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class UtilityPreconditionAttribute : UtilityGraphTypeAttribute
    {
        public UtilityPreconditionAttribute(string path, string tooltip = null) : base(path, tooltip)
        {
        }
    }

    /// <summary>Exposes an <see cref="IResponseCurve"/> shape in the Utility AI graph under <see cref="Path"/>.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class UtilityResponseCurveAttribute : UtilityGraphTypeAttribute
    {
        public UtilityResponseCurveAttribute(string path, string tooltip = null) : base(path, tooltip)
        {
        }
    }

    /// <summary>Exposes an <see cref="IScoreCombiner"/> or <see cref="IUtilitySelector"/> in the graph.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class UtilityStrategyAttribute : UtilityGraphTypeAttribute
    {
        public UtilityStrategyAttribute(string path, string tooltip = null) : base(path, tooltip)
        {
        }
    }

    public abstract class UtilityGraphTypeAttribute : Attribute
    {
        /// <summary>Menu path in the graph's type picker, e.g. "Ship/Speed".</summary>
        public string Path { get; }
        public string Tooltip { get; }

        protected UtilityGraphTypeAttribute(string path, string tooltip)
        {
            Path = path;
            Tooltip = tooltip;
        }
    }
}
