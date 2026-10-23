namespace CQC.Game.AI.Utility.Curves.Editor
{
    /// <summary>
    /// Whatever owns a curve being edited in <see cref="ResponseCurveWindow"/> (e.g. a Utility AI Value node). Keeps
    /// the curve editor free of any knowledge of where curves are stored.
    /// </summary>
    public interface IResponseCurveHost
    {
        /// <summary>False once the owner is gone (deleted, graph closed); the window then closes.</summary>
        bool IsAlive { get; }

        IResponseCurve Curve { get; }

        /// <summary>X axis title, e.g. "Speed (m/s)".</summary>
        string AxisLabel { get; }

        /// <summary>Unit after numbers in the readout, e.g. "m/s"; may be empty.</summary>
        string Unit { get; }

        /// <summary>The raw value being read right now (e.g. by an agent the debugger watches), or null.</summary>
        float? Live { get; }

        /// <summary>Stores <paramref name="curve"/> (already a copy); <paramref name="action"/> names the change.</summary>
        void SetCurve(IResponseCurve curve, string action);
    }
}
