using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// One thing a brain can choose to do (Flee, Attack…). Derive a class per option and mark it
    /// <see cref="UtilityAttribute"/>; it becomes a node in the graph. Value nodes wired into its Inputs are scored
    /// through their curves and multiplied (override <see cref="Combine"/> to change that); Precondition nodes wired
    /// into Requires must all pass. Serialized fields on the subclass become extra ports for its own settings.
    /// </summary>
    [Serializable]
    public abstract class Utility
    {
        [SerializeField, HideInInspector] private string displayName;
        [SerializeField, HideInInspector] private List<UtilityInput> inputs = new();
        [SerializeReference, HideInInspector] private List<IPrecondition> requires = new();
        [SerializeField, HideInInspector] private float weight = 1f;

        /// <summary>Shown in the debugger and in <see cref="BrainDecision.OptionName"/>.</summary>
        public string Name => string.IsNullOrEmpty(displayName) ? GetType().Name : displayName;

        public IReadOnlyList<UtilityInput> Inputs => inputs;
        public IReadOnlyList<IPrecondition> Requires => requires;
        public float Weight => weight;

        /// <summary>Wiring from the graph; set by the importer and by tests.</summary>
        public void Configure(string name, IEnumerable<UtilityInput> newInputs, IEnumerable<IPrecondition> newRequires,
            float newWeight = 1f)
        {
            displayName = name;
            inputs.Clear();
            requires.Clear();
            if (newInputs != null)
                inputs.AddRange(newInputs);
            if (newRequires != null)
                requires.AddRange(newRequires);
            UnityEngine.Debug.Assert(newWeight >= 0f, $"Utility AI: {name} weight is {newWeight}; it must not be negative.");
            weight = Mathf.Max(0f, newWeight);
        }

        /// <summary>Scores the Combine result (0..1) times <see cref="Weight"/> (any value ≥ 0) and records why.</summary>
        public float Evaluate(IUtilityBrain brain, UtilityScoreTrace trace)
        {
            for (int i = 0; i < requires.Count; i++)
            {
                if (requires[i] == null || !requires[i].IsMet(brain))
                {
                    trace.FailedPrecondition = i;
                    return trace.Score = 0f;
                }
            }
            if (!CanRun(brain))
            {
                trace.FailedPrecondition = requires.Count;
                return trace.Score = 0f;
            }

            int count = Mathf.Min(inputs.Count, trace.InputCapacity);
            for (int i = 0; i < count; i++)
                inputs[i].Evaluate(brain, ref trace.Input(i));
            trace.InputCount = count;

            float combined = Combine(brain, new UtilityInputs(inputs, trace.Inputs));
            ScoreRange.Assert(combined, Name, "Combine result");
            return trace.Score = Mathf.Clamp01(combined) * weight;
        }

        /// <summary>Extra gate in code, checked after the wired preconditions. Default: always true.</summary>
        protected virtual bool CanRun(IUtilityBrain brain) => true;

        /// <summary>
        /// Merges the input scores into this utility's score, which must be 0..1 (asserted, then clamped). Default: <see cref="UtilityInputs.MultiplyCompensated"/>.
        /// Override to weigh specific inputs, e.g. <c>inputs.Score&lt;Health&gt;() * 0.5f + inputs.Score&lt;Ammo&gt;() * 0.5f</c>.
        /// </summary>
        protected virtual float Combine(IUtilityBrain brain, UtilityInputs inputs) => inputs.MultiplyCompensated();
    }
}
