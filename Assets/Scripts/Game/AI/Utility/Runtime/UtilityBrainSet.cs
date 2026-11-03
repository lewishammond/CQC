using System;
using System.Collections.Generic;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Scoring;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace CQC.Game.AI.Utility.Runtime
{
    /// <summary>
    /// All brains of one agent, evaluated side by side. Each tick: score the utilities due brains need (once each,
    /// cached), let every due brain pick its winner against its siblings' previous snapshots, then publish all
    /// decisions together and notify. Plain C# so it can be driven by <see cref="UtilityAgent"/> or by tests.
    /// </summary>
    public sealed class UtilityBrainSet
    {
        private readonly UtilityBrain[] m_Brains;
        private readonly bool[] m_Due;
        private readonly Utility[] m_Utilities;
        private readonly UtilityScoreTrace[] m_UtilityTraces;
        private readonly UtilityScoreTrace[] m_TargetTraces;
        private readonly Object[] m_UtilityTargets;
        private readonly List<Object> m_TargetBuffer = new();
        private readonly float[] m_UtilityScores;
        private readonly int[] m_ScoredStamp;
        private readonly List<IUtilityBrainObserver> m_Observers = new();
        private readonly UtilitySchedule m_Schedule;
        private int m_Stamp;

        private readonly List<Utility> m_MergedUtilities = new();
        private readonly List<BrainDefinition> m_MergedBrains = new();
        private readonly List<UtilityGraphAsset> m_UtilitySources = new();

        public UtilityBrainSet(UtilityGraphAsset graph, IUtilityAgent agent, UtilitySchedule schedule = null, int salt = 0)
            : this(graph, null, agent, schedule, salt) { }

        /// <param name="layer">Optional mode layer merged into <paramref name="graph"/> (see <see cref="UtilityGraphLayering"/>).</param>
        public UtilityBrainSet(UtilityGraphAsset graph, UtilityGraphAsset layer, IUtilityAgent agent,
            UtilitySchedule schedule = null, int salt = 0)
        {
            Graph = graph ? graph : throw new ArgumentNullException(nameof(graph));
            Layer = layer;
            Agent = agent;
            m_Schedule = schedule ?? new UtilitySchedule();
            Random = new Random(m_Schedule.CreateSeed(salt));
            Difficulty = agent?.Difficulty;
            UtilityGraphLayering.Merge(graph, layer, Difficulty, m_MergedUtilities, m_MergedBrains, m_UtilitySources);
            IReadOnlyList<Utility> utilities = m_MergedUtilities;
            IReadOnlyList<BrainDefinition> brains = m_MergedBrains;

            int utilityCount = utilities.Count;
            m_Utilities = new Utility[utilityCount];
            m_UtilityTraces = new UtilityScoreTrace[utilityCount];
            m_TargetTraces = new UtilityScoreTrace[utilityCount];
            m_UtilityTargets = new Object[utilityCount];
            m_UtilityScores = new float[utilityCount];
            m_ScoredStamp = new int[utilityCount];
            for (int i = 0; i < utilityCount; i++)
            {
                m_Utilities[i] = utilities[i];
                m_UtilityTraces[i] = UtilityScoreTrace.For(m_Utilities[i]);
                if (m_Utilities[i]?.Targets != null)
                    m_TargetTraces[i] = UtilityScoreTrace.For(m_Utilities[i]);
            }

            m_Brains = new UtilityBrain[brains.Count];
            m_Due = new bool[m_Brains.Length];
            for (int i = 0; i < m_Brains.Length; i++)
            {
                m_Brains[i] = new UtilityBrain(this, i, brains[i]);
                m_Brains[i].Interval = m_Schedule.GetInterval(brains[i]);
            }

        }

        /// <summary>The core graph.</summary>
        public UtilityGraphAsset Graph { get; }

        /// <summary>The mode layer merged into <see cref="Graph"/>, or null.</summary>
        public UtilityGraphAsset Layer { get; }

        public IUtilityAgent Agent { get; }

        /// <summary>The graph utility <paramref name="index"/> came from (core or layer), for debug tools.</summary>
        public UtilityGraphAsset GetUtilitySource(int index)
            => index >= 0 && index < m_UtilitySources.Count ? m_UtilitySources[index] : Graph;

        /// <summary>The difficulty whose copy of the graph is running. Null = Default.</summary>
        public UtilityDifficulty Difficulty { get; private set; }
        public IReadOnlyList<UtilityBrain> Brains => m_Brains;
        public int UtilityCount => m_Utilities.Length;

        /// <summary>The agent's random stream (phase offsets).</summary>
        public Random Random { get; }

        /// <summary>Raised per brain whose winner changed, after all due brains have published.</summary>
        public event Action<UtilityBrain> DecisionChanged;

        /// <summary>
        /// Switches to the graph compiled for <paramref name="difficulty"/> without restarting: brains keep their current
        /// decision, commit and cooldown timers, and use the new settings from their next evaluation.
        /// </summary>
        public void SetDifficulty(UtilityDifficulty difficulty)
        {
            if (difficulty == Difficulty)
                return;
            Difficulty = difficulty;
            UtilityGraphLayering.Merge(Graph, Layer, difficulty, m_MergedUtilities, m_MergedBrains, m_UtilitySources);
            IReadOnlyList<Utility> utilities = m_MergedUtilities;
            for (int i = 0; i < m_Utilities.Length && i < utilities.Count; i++)
                m_Utilities[i] = utilities[i];
            IReadOnlyList<BrainDefinition> brains = m_MergedBrains;
            for (int i = 0; i < m_Brains.Length && i < brains.Count; i++)
            {
                m_Brains[i].SetDefinition(brains[i]);
                m_Brains[i].Interval = m_Schedule.GetInterval(brains[i]);
            }
        }

        public Utility GetUtility(int index) => index >= 0 && index < m_Utilities.Length ? m_Utilities[index] : null;

        /// <summary>Latest breakdown of utility <paramref name="index"/>; overwritten on its next scoring.</summary>
        public UtilityScoreTrace GetUtilityTrace(int index) => m_UtilityTraces[index];

        public float GetLastUtilityScore(int index) => m_UtilityScores[index];

        /// <summary>The best target from utility <paramref name="index"/>'s latest scoring, or null.</summary>
        public Object GetLastUtilityTarget(int index) => index >= 0 && index < m_UtilityTargets.Length ? m_UtilityTargets[index] : null;

        public UtilityBrain GetBrain(UtilityBrainId id)
        {
            if (id == null)
                return null;
            foreach (UtilityBrain brain in m_Brains)
            {
                if (brain.Id == id)
                    return brain;
            }
            return null;
        }

        public void AddObserver(IUtilityBrainObserver observer)
        {
            if (observer != null && !m_Observers.Contains(observer))
                m_Observers.Add(observer);
        }

        public void RemoveObserver(IUtilityBrainObserver observer) => m_Observers.Remove(observer);

        /// <summary>Sets each brain's first tick, phase-offset per <see cref="UtilitySchedule.OffsetMode"/>.</summary>
        public void Start(float time)
        {
            foreach (UtilityBrain brain in m_Brains)
            {
                float offset = m_Schedule.OffsetMode == TickOffsetMode.None || brain.Interval <= 0f
                    ? 0f
                    : (float)(Random.NextDouble() * brain.Interval);
                brain.NextTickTime = time + offset;
            }
        }

        /// <summary>Evaluates every brain that is due at <paramref name="time"/>. Returns how many evaluated.</summary>
        public int Tick(float time, int frame)
        {
            int dueCount = 0;
            for (int i = 0; i < m_Brains.Length; i++)
            {
                m_Due[i] = time >= m_Brains[i].NextTickTime;
                if (m_Due[i])
                    dueCount++;
            }

            if (dueCount > 0)
                Run(time, frame);
            return dueCount;
        }

        /// <summary>Evaluates one brain immediately, regardless of its schedule.</summary>
        public BrainDecision EvaluateNow(UtilityBrain brain, float time, int frame)
        {
            for (int i = 0; i < m_Brains.Length; i++)
                m_Due[i] = m_Brains[i] == brain;
            Run(time, frame);
            return brain.Current;
        }

        /// <summary>Evaluates every brain immediately, regardless of schedule.</summary>
        public void EvaluateAll(float time, int frame)
        {
            for (int i = 0; i < m_Due.Length; i++)
                m_Due[i] = true;
            Run(time, frame);
        }

        private void Run(float time, int frame)
        {
            m_Stamp++;

            for (int i = 0; i < m_Brains.Length; i++)
            {
                if (m_Due[i])
                    m_Brains[i].EvaluatePending(time, frame);
            }

            for (int i = 0; i < m_Brains.Length; i++)
            {
                if (!m_Due[i])
                    continue;
                UtilityBrain brain = m_Brains[i];
                brain.Publish(time);
                // Keep the phase while on schedule; resync if we fell a whole interval behind.
                float next = brain.NextTickTime + brain.Interval;
                brain.NextTickTime = brain.Interval <= 0f ? time : next > time ? next : time + brain.Interval;
            }

            for (int i = 0; i < m_Brains.Length; i++)
            {
                if (!m_Due[i])
                    continue;
                UtilityBrain brain = m_Brains[i];
                for (int o = 0; o < m_Observers.Count; o++)
                    m_Observers[o].OnBrainEvaluated(brain);
                if (brain.Current.Changed)
                    DecisionChanged?.Invoke(brain);
            }
        }

        /// <summary>Scores a utility once per run; later requests in the same run reuse the cached score.</summary>
        internal float ScoreUtility(int index, UtilityBrain requester)
        {
            if (index < 0 || index >= m_Utilities.Length)
                return 0f;
            if (m_ScoredStamp[index] == m_Stamp)
                return m_UtilityScores[index];

            m_ScoredStamp[index] = m_Stamp;
            UtilityScoreTrace trace = m_UtilityTraces[index];
            trace.Reset();
            Utility utility = m_Utilities[index];
            m_UtilityTargets[index] = null;
            float score = utility == null ? 0f
                : utility.Targets != null ? ScoreTargets(index, utility, requester, trace)
                : utility.Evaluate(requester, trace);
            if (float.IsNaN(score))
                score = 0f;
            trace.Score = score;
            m_UtilityScores[index] = score;
            return score;
        }

        /// <summary>Scores a utility once per target, keeping the best target and its breakdown.</summary>
        private float ScoreTargets(int index, Utility utility, UtilityBrain requester, UtilityScoreTrace trace)
        {
            m_TargetBuffer.Clear();
            utility.Targets.GetTargets(requester, m_TargetBuffer);
            UtilityScoreTrace candidate = m_TargetTraces[index];
            float best = 0f;
            int count = 0;
            foreach (Object target in m_TargetBuffer)
            {
                if (target == null)
                    continue;
                candidate.Reset();
                requester.BeginTarget(target);
                float score = utility.Evaluate(requester, candidate);
                if (float.IsNaN(score))
                    score = 0f;
                if (count++ == 0 || score > best)
                {
                    best = score;
                    m_UtilityTargets[index] = target;
                    trace.CopyFrom(candidate);
                }
            }
            requester.EndTarget();
            m_TargetBuffer.Clear();
            trace.TargetCount = count;
            return best;
        }
    }
}
