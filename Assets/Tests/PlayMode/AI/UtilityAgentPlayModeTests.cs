using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CQC.Game.AI.Utility.Debugging;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using Object = UnityEngine.Object;
#if CQC_DEBUG_AI_DECISIONS
#endif

namespace CQC.Game.AI.Utility.PlayModeTests
{
    [Serializable]
    public sealed class SettableValue : IUtilityValueProvider
    {
        public float Value;

        public float GetValue(IUtilityBrain brain) => Value;
    }

    [Serializable]
    public sealed class PlayUtility : Utility
    {
    }

    /// <summary>Drives a real <see cref="UtilityAgent"/> through Update with a graph asset built in code.</summary>
    public sealed class UtilityAgentPlayModeTests
    {
        private sealed class CountingObserver : IUtilityBrainObserver
        {
            public int Evaluations;

            public void OnBrainEvaluated(UtilityBrain brain) => Evaluations++;
        }

        private readonly List<Object> m_Created = new();
        private UtilityBrainId m_Move;

        [SetUp]
        public void SetUp()
        {
            m_Move = Track(ScriptableObject.CreateInstance<UtilityBrainId>());
            m_Move.name = "Move";
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in m_Created)
            {
                if (created != null)
                    Object.Destroy(created);
            }
            m_Created.Clear();
        }

        private T Track<T>(T created) where T : Object
        {
            m_Created.Add(created);
            return created;
        }

        private static Utility MakeUtility(string name, SettableValue value)
        {
            var utility = new PlayUtility();
            utility.Configure(name, new[] { new UtilityInput(value) }, null);
            return utility;
        }

        /// <summary>One "Move" brain choosing between A and B; values stay live so tests can change them.</summary>
        private UtilityAgent CreateAgent(SettableValue a, SettableValue b, float momentum = 0.1f, float tickInterval = 0f)
        {
            var graph = Track(ScriptableObject.CreateInstance<UtilityGraphAsset>());
            graph.SetContent(new[] { MakeUtility("A", a), MakeUtility("B", b) },
                new[] { new BrainDefinition(m_Move, new[] { 0, 1 }, momentum, 0.01f, tickInterval) });

            var agent = Track(new GameObject("Agent")).AddComponent<UtilityAgent>();
            agent.Schedule.OffsetMode = TickOffsetMode.None;
            agent.SetGraph(graph);
            return agent;
        }

        [UnityTest]
        public IEnumerator Agent_TicksInUpdate_AndRaisesDecisionChanged()
        {
            UtilityAgent agent = CreateAgent(new SettableValue { Value = 0.8f }, new SettableValue { Value = 0.2f });
            string announced = null;
            agent.DecisionChanged += (brain, decision) => announced = decision.OptionName;

            yield return null;
            yield return null;

            Assert.That(announced, Is.EqualTo("A"));
            Assert.That(agent.GetBrain(m_Move).Current.OptionName, Is.EqualTo("A"));
            Assert.That(UtilityAgent.Active, Has.Member(agent));
        }

        [UnityTest]
        public IEnumerator Decision_FollowsValues_WithMomentum()
        {
            var a = new SettableValue { Value = 0.6f };
            var b = new SettableValue { Value = 0.5f };
            UtilityAgent agent = CreateAgent(a, b, momentum: 0.1f);
            yield return null;
            yield return null;
            Assert.That(agent.GetBrain(m_Move).Current.OptionName, Is.EqualTo("A"));

            b.Value = 0.65f; // beats A's 0.6 but not A's 0.66 with momentum
            yield return null;
            yield return null;
            Assert.That(agent.GetBrain(m_Move).Current.OptionName, Is.EqualTo("A"), "Momentum holds the current winner.");

            b.Value = 0.7f;
            yield return null;
            yield return null;
            Assert.That(agent.GetBrain(m_Move).Current.OptionName, Is.EqualTo("B"));
        }

        [UnityTest]
        public IEnumerator TickInterval_SpacesOutEvaluations()
        {
            UtilityAgent agent = CreateAgent(new SettableValue { Value = 0.8f }, new SettableValue { Value = 0.2f },
                tickInterval: 0.5f);
            var observer = new CountingObserver();
            agent.BrainSet.AddObserver(observer);

            yield return new WaitForSeconds(0.2f);
            Assert.That(observer.Evaluations, Is.EqualTo(1), "Only the first evaluation inside the interval.");

            yield return new WaitForSeconds(0.5f);
            Assert.That(observer.Evaluations, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator DisablingAgent_RemovesItFromActive()
        {
            UtilityAgent agent = CreateAgent(new SettableValue { Value = 0.8f }, new SettableValue());
            yield return null;
            Assert.That(UtilityAgent.Active, Has.Member(agent));

            agent.enabled = false;
            Assert.That(UtilityAgent.Active, Has.No.Member(agent));
        }

#if CQC_DEBUG_AI_DECISIONS
        [UnityTest]
        public IEnumerator Recorder_RecordsOnlyWhileAttached()
        {
            UtilityAgent agent = CreateAgent(new SettableValue { Value = 0.8f }, new SettableValue { Value = 0.2f });
            var recorder = new UtilityDecisionRecorder(agent.BrainSet, 64);
            recorder.Attach();
            yield return null;
            yield return null;
            int recorded = recorder.Histories[0].Count;
            Assert.That(recorded, Is.GreaterThan(0));
            Assert.That(recorder.Histories[0].Winner(recorded - 1), Is.EqualTo(0));

            recorder.Detach();
            yield return null;
            yield return null;
            Assert.That(recorder.Histories[0].Count, Is.EqualTo(recorded));
        }
#endif
    }
}
