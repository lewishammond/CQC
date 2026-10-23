using System;
using System.Collections.Generic;
using CQC.Game.AI.Utility.Scoring;

namespace CQC.Game.AI.Utility.Nodes
{
    /// <summary>
    /// The scored inputs of a utility, handed to <see cref="Utility"/>'s <c>Combine</c>. Look inputs up by their Value
    /// type (<c>inputs.Score&lt;ShipSpeed&gt;()</c>) instead of relying on wiring order. Stack-only; does not allocate.
    /// </summary>
    public readonly ref struct UtilityInputs
    {
        private readonly IReadOnlyList<UtilityInput> m_Inputs;
        private readonly ReadOnlySpan<InputTrace> m_Traces;

        public UtilityInputs(IReadOnlyList<UtilityInput> inputs, ReadOnlySpan<InputTrace> traces)
        {
            m_Inputs = inputs;
            m_Traces = traces;
        }

        public int Count => m_Traces.Length;

        /// <summary>Input <paramref name="index"/> after its curve (0..1).</summary>
        public float Score(int index) => m_Traces[index].Score;

        /// <summary>Input <paramref name="index"/> before its curve, in the Value's own units.</summary>
        public float Raw(int index) => m_Traces[index].Raw;

        public IUtilityValueProvider Provider(int index) => m_Inputs[index].Provider;

        /// <summary>True when a Value of type <typeparamref name="T"/> is wired in.</summary>
        public bool Has<T>() where T : IUtilityValueProvider => IndexOf<T>() >= 0;

        /// <summary>Curved score of the first <typeparamref name="T"/> Value, or <paramref name="fallback"/> if none is wired.</summary>
        public float Score<T>(float fallback = 0f) where T : IUtilityValueProvider
        {
            int index = IndexOf<T>();
            return index >= 0 ? m_Traces[index].Score : fallback;
        }

        /// <summary>Raw value of the first <typeparamref name="T"/> Value, or <paramref name="fallback"/> if none is wired.</summary>
        public float Raw<T>(float fallback = 0f) where T : IUtilityValueProvider
        {
            int index = IndexOf<T>();
            return index >= 0 ? m_Traces[index].Raw : fallback;
        }

        /// <summary>
        /// Index of the <paramref name="occurrence"/>-th <typeparamref name="T"/> Value (0 = first), or -1. Use it when
        /// the same Value type is wired in more than once.
        /// </summary>
        public int IndexOf<T>(int occurrence = 0) where T : IUtilityValueProvider
        {
            for (int i = 0; i < m_Traces.Length; i++)
            {
                if (m_Inputs[i].Provider is T && occurrence-- == 0)
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// Every score multiplied, compensated so utilities with many inputs are not punished (Dave Mark's IAUS). Any
        /// input at 0 gives 0. No inputs gives 1. This is what <c>Combine</c> does by default.
        /// </summary>
        public float MultiplyCompensated()
        {
            if (m_Traces.Length == 0)
                return 1f;
            float product = 1f;
            for (int i = 0; i < m_Traces.Length; i++)
                product *= m_Traces[i].Score;
            if (product <= 0f || m_Traces.Length == 1)
                return product;
            float modification = 1f - 1f / m_Traces.Length;
            return product + (1f - product) * modification * product;
        }

        /// <summary>Plain average of the scores; no inputs gives 1.</summary>
        public float Average()
        {
            if (m_Traces.Length == 0)
                return 1f;
            float sum = 0f;
            for (int i = 0; i < m_Traces.Length; i++)
                sum += m_Traces[i].Score;
            return sum / m_Traces.Length;
        }
    }
}
