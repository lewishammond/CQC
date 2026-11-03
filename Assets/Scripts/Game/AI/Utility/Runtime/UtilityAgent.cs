using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Definitions;

namespace CQC.Game.AI.Utility.Runtime
{
    /// <summary>
    /// Runs a compiled Utility AI graph on this GameObject: every brain (Movement, Shoot, Plan…) evaluates on its own
    /// tick interval and publishes its own winner. Consumers poll <see cref="GetBrain"/> or listen to
    /// <see cref="DecisionChanged"/>; acting on decisions is up to them.
    /// </summary>
    [DisallowMultipleComponent]
    [AutoStaticsCleanup]
    public sealed partial class UtilityAgent : MonoBehaviour, IUtilityAgent
    {
        private static readonly List<UtilityAgent> s_Active = new();

        [SerializeField] private UtilityGraphAsset graph;
        [SerializeField, Tooltip("Optional mode layer (e.g. Capture the Flag) merged into the graph's brains. Usually set by the bot installer from the game mode.")]
        private UtilityGraphAsset layer;
        [SerializeField] private UtilitySchedule schedule = new();
        [SerializeField, Tooltip("Picks the graph's By Difficulty values. Empty = Default. Can change during play.")]
        private UtilityDifficulty difficulty;

        private readonly Dictionary<Type, object> m_ComponentCache = new();
        private UtilityBrainSet m_BrainSet;
        private bool m_Started;

        /// <summary>Enabled agents, for debugging tools.</summary>
        public static IReadOnlyList<UtilityAgent> Active => s_Active;

        /// <summary>Raised when an agent's brain set is (re)built; lets debug tools re-attach observers.</summary>
        public static event Action<UtilityAgent> BrainSetCreated;

        /// <summary>A brain's winner changed. Raised after all brains due this frame have published.</summary>
        public event Action<IUtilityBrain, BrainDecision> DecisionChanged;

        public UtilityGraphAsset Graph => graph;
        public UtilityGraphAsset Layer => layer;
        public UtilitySchedule Schedule => schedule;
        public UtilityBrainSet BrainSet => m_BrainSet;
        public GameObject Owner => gameObject;

        /// <summary>The difficulty this agent plays at. Setting it switches brains to that difficulty's values right away.</summary>
        public UtilityDifficulty Difficulty
        {
            get => difficulty;
            set
            {
                difficulty = value;
                m_BrainSet?.SetDifficulty(value);
            }
        }

        private void Awake() => Build();

        private void OnEnable() => s_Active.Add(this);

        private void OnDisable() => s_Active.Remove(this);

        private void Start()
        {
            m_Started = true;
            m_BrainSet?.Start(Time.time);
        }

        private void Update() => m_BrainSet?.Tick(Time.time, Time.frameCount);

        /// <summary>Swaps the graph at runtime; brains restart with fresh state.</summary>
        public void SetGraph(UtilityGraphAsset newGraph) => SetGraphs(newGraph, null);

        /// <summary>Swaps the core graph and mode layer at runtime; brains restart with fresh state.</summary>
        public void SetGraphs(UtilityGraphAsset core, UtilityGraphAsset modeLayer)
        {
            graph = core;
            layer = modeLayer;
            Build();
            if (m_Started)
                m_BrainSet?.Start(Time.time);
        }

        public IUtilityBrain GetBrain(UtilityBrainId id) => m_BrainSet?.GetBrain(id);

        /// <summary>Evaluates one brain now, outside its schedule, and returns its decision.</summary>
        public BrainDecision Evaluate(UtilityBrainId id)
        {
            UtilityBrain brain = m_BrainSet?.GetBrain(id);
            return brain != null ? m_BrainSet.EvaluateNow(brain, Time.time, Time.frameCount) : BrainDecision.None;
        }

        public T GetCachedComponent<T>() where T : class
        {
            if (m_ComponentCache.TryGetValue(typeof(T), out object cached))
                return cached as T;

            T component = GetComponent<T>();
            // Unity's fake-null: store a real null so absent components stay null.
            object stored = component is UnityEngine.Object unityObject && unityObject == null ? null : component;
            m_ComponentCache[typeof(T)] = stored;
            return stored as T;
        }

        private void Build()
        {
            if (m_BrainSet != null)
                m_BrainSet.DecisionChanged -= OnBrainDecisionChanged;

            m_BrainSet = graph != null ? new UtilityBrainSet(graph, layer, this, schedule, GetEntityId().GetHashCode()) : null;
            if (m_BrainSet == null)
                return;

            m_BrainSet.DecisionChanged += OnBrainDecisionChanged;
            BrainSetCreated?.Invoke(this);
        }

        private void OnBrainDecisionChanged(UtilityBrain brain) => DecisionChanged?.Invoke(brain, brain.Current);
    }
}
