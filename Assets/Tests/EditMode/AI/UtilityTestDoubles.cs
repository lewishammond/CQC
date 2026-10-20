using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.AI.Utility.Tests
{
    // Test doubles deliberately carry no graph attributes so they never show up in real graphs.

    /// <summary>Returns a value the test sets; counts calls.</summary>
    [Serializable]
    public sealed class FakeValueProvider : IUtilityValueProvider
    {
        public float Value;
        public int Calls;

        public FakeValueProvider(float value = 0f) => Value = value;

        public float GetValue(IUtilityBrain brain)
        {
            Calls++;
            return Value;
        }
    }

    [Serializable]
    public sealed class FakePrecondition : IPrecondition
    {
        public bool Met = true;

        public FakePrecondition(bool met = true) => Met = met;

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
        public T GetCachedComponent<T>() where T : class => null;
        public IUtilityBrain GetBrain(UtilityBrainId id) => Set?.GetBrain(id);
    }

    /// <summary>Builds graphs in code and cleans up the ScriptableObjects it made.</summary>
    public sealed class UtilityTestGraph : IDisposable
    {
        private readonly List<UnityEngine.Object> m_Created = new();

        public readonly List<IUtility> Utilities = new();
        public readonly List<BrainDefinition> Brains = new();

        public UtilityBrainId Id(string name)
        {
            var id = ScriptableObject.CreateInstance<UtilityBrainId>();
            id.name = name;
            m_Created.Add(id);
            return id;
        }

        public int AddUtility(string name, params UtilityInput[] inputs) => AddUtility(new GraphUtility(name, inputs));

        public int AddUtility(IUtility utility)
        {
            Utilities.Add(utility);
            return Utilities.Count - 1;
        }

        public static UtilityInput Input(FakeValueProvider provider, float weight = 1f) =>
            new UtilityInput(provider, UtilityInputMode.Raw, weight: weight);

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
