using System;
using System.Collections.Generic;
using UnityEngine;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Utility.Tests
{
    // Test doubles deliberately carry no graph attributes so they never show up in real graphs.

    /// <summary>Returns a value the test sets; counts calls.</summary>
    [Serializable]
    public sealed class FakeValueProvider : IUtilityValueProvider
    {
        public float Value;
        public int Calls;

        public FakeValueProvider() { }

        public FakeValueProvider(float value) => Value = value;

        public float GetValue(IUtilityBrain brain)
        {
            Calls++;
            return Value;
        }
    }

    /// <summary>A utility with default behaviour (multiply inputs).</summary>
    [Serializable]
    public sealed class TestUtility : Utility
    {
    }

    /// <summary>Overrides the code hooks: CanRun gate and averaging instead of multiplying.</summary>
    [Serializable]
    public sealed class AveragingUtility : Utility
    {
        public bool Allowed = true;

        protected override bool CanRun(IUtilityBrain brain) => Allowed;

        protected override float Combine(IUtilityBrain brain, UtilityInputs inputs) => inputs.Average();
    }

    /// <summary>Declares that its Combine reads <see cref="OtherValueProvider"/>.</summary>
    [Serializable, UtilityUsesInputs(typeof(OtherValueProvider))]
    public sealed class UsesOtherUtility : Utility
    {
    }

    /// <summary>Breaks the 0..1 rule on purpose.</summary>
    [Serializable]
    public sealed class OverflowingUtility : Utility
    {
        protected override float Combine(IUtilityBrain brain, UtilityInputs inputs) => 3f;
    }

    /// <summary>A second Value type, for typed lookups.</summary>
    [Serializable]
    public sealed class OtherValueProvider : IUtilityValueProvider
    {
        public float Value;

        public float GetValue(IUtilityBrain brain) => Value;
    }

    /// <summary>Scores by type rather than wiring order: the Other input only.</summary>
    [Serializable]
    public sealed class TypedUtility : Utility
    {
        public float SeenRaw;

        protected override float Combine(IUtilityBrain brain, UtilityInputs inputs)
        {
            SeenRaw = inputs.Raw<OtherValueProvider>(-1f);
            return inputs.Score<OtherValueProvider>();
        }
    }

    [Serializable]
    public sealed class FakePrecondition : IPrecondition
    {
        public bool Met = true;

        public FakePrecondition() { }

        public FakePrecondition(bool met) => Met = met;

        public bool IsMet(IUtilityBrain brain) => Met;
    }

    /// <summary>Scores 1 when a sibling brain's last published winner is the given option.</summary>
    [Serializable]
    public sealed class SiblingWinnerProvider : IUtilityValueProvider
    {
        public UtilityBrainId Sibling;
        public int Option;

        public float GetValue(IUtilityBrain brain)
        {
            IUtilityBrain sibling = brain.Agent.GetBrain(Sibling);
            return sibling != null && sibling.Current.Option == Option ? 1f : 0f;
        }
    }

    public sealed class FakeAgent : IUtilityAgent
    {
        public UtilityBrainSet Set;

        public GameObject Owner => null;
        public UtilityDifficulty Difficulty { get; set; }
        public T GetCachedComponent<T>() where T : class => null;
        public IUtilityBrain GetBrain(UtilityBrainId id) => Set?.GetBrain(id);
    }

    /// <summary>Returns the targets the test sets.</summary>
    [Serializable]
    public sealed class FakeTargetSource : IUtilityTargetSource
    {
        public readonly List<UnityEngine.Object> Targets = new();

        public void GetTargets(IUtilityBrain brain, List<UnityEngine.Object> targets) => targets.AddRange(Targets);
    }

    /// <summary>Scores the target being scored by looking it up in a table.</summary>
    [Serializable]
    public sealed class TargetScoreProvider : TargetValue<UnityEngine.Object>
    {
        public readonly Dictionary<UnityEngine.Object, float> Scores = new();

        protected override float GetValue(IUtilityBrain brain, UnityEngine.Object target) =>
            Scores.TryGetValue(target, out float score) ? score : 0f;
    }

    /// <summary>Passes only for the action ids the test allows; any other kind of target fails.</summary>
    [Serializable]
    public sealed class AllowedTargetPrecondition : TargetPrecondition<UtilityActionId>
    {
        public readonly HashSet<UtilityActionId> Allowed = new();

        protected override bool IsMet(IUtilityBrain brain, UtilityActionId target) => Allowed.Contains(target);
    }

    /// <summary>Builds graphs in code and cleans up the ScriptableObjects it made.</summary>
    public sealed class UtilityTestGraph : IDisposable
    {
        private readonly List<UnityEngine.Object> m_Created = new();

        public readonly List<Utility> Utilities = new();
        public readonly List<BrainDefinition> Brains = new();

        public UtilityBrainId Id(string name)
        {
            var id = ScriptableObject.CreateInstance<UtilityBrainId>();
            id.name = name;
            m_Created.Add(id);
            return id;
        }

        public int AddUtility(string name, params UtilityInput[] inputs) => AddUtility(name, null, inputs);

        public int AddUtility(string name, IPrecondition[] requires, params UtilityInput[] inputs)
        {
            var utility = new TestUtility();
            utility.Configure(name, inputs, requires);
            return AddUtility(utility);
        }

        public int AddUtility(Utility utility)
        {
            Utilities.Add(utility);
            return Utilities.Count - 1;
        }

        public static UtilityInput Input(IUtilityValueProvider provider) => new UtilityInput(provider);

        public UtilityBrainSet Build(out FakeAgent agent, UtilitySchedule schedule = null)
        {
            var asset = ScriptableObject.CreateInstance<UtilityGraphAsset>();
            m_Created.Add(asset);
            asset.SetContent(Utilities, Brains);
            agent = new FakeAgent();
            agent.Set = new UtilityBrainSet(asset, agent, schedule ?? new UtilitySchedule { OffsetMode = TickOffsetMode.None });
            return agent.Set;
        }

        public void Dispose()
        {
            foreach (UnityEngine.Object created in m_Created)
                UnityEngine.Object.DestroyImmediate(created);
        }
    }
}
