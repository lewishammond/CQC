using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using Random = System.Random;

namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// All brains of one agent, evaluated side by side. Each tick: score the utilities due brains need (once each,
    /// cached), let every due brain pick its winner against its siblings' previous snapshots, then publish all
    /// decisions together and notify. Plain C# so it can be driven by <see cref="UtilityAgent"/> or by tests.
    /// </summary>
    public sealed class UtilityBrainSet
    {
        [NoAutoStaticsCleanup] internal static readonly IUtilitySelector DefaultSelector = new HighestScoreSelector();

        private readonly UtilityBrain[] m_Brains;
        private readonly bool[] m_Due;
        private readonly IUtility[] m_Utilities;
        private readonly UtilityScoreTrace[] m_UtilityTraces;
        private readonly float[] m_UtilityScores;
        private readonly int[] m_ScoredStamp;
        private readonly List<IUtilityBrainObserver> m_Observers = new();
        private readonly ScoreSource m_ScoreSource;
        private readonly UtilitySchedule m_Schedule;
        private int m_Stamp;

        public UtilityBrainSet(UtilityGraphAsset graph, IUtilityAgent agent, UtilitySchedule schedule = null, int salt = 0)
        {
            Graph = graph ? graph : throw new ArgumentNullException(nameof(graph));
            Agent = agent;
            m_Schedule = schedule ?? new UtilitySchedule();
            Random = new Random(m_Schedule.CreateSeed(salt));

            int utilityCount = graph.Utilities.Count;
            m_Utilities = new IUtility[utilityCount];
            m_UtilityTraces = new UtilityScoreTrace[utilityCount];
            m_UtilityScores = new float[utilityCount];
            m_ScoredStamp = new int[utilityCount];
            for (int i = 0; i < utilityCount; i++)
            {
                m_Utilities[i] = graph.Utilities[i];
                m_UtilityTraces[i] = new UtilityScoreTrace(m_Utilities[i]?.InputCount ?? 0);
            }

            m_Brains = new UtilityBrain[graph.Brains.Count];
            m_Due = new bool[m_Brains.Length];
            for (int i = 0; i < m_Brains.Length; i++)
            {
                m_Brains[i] = new UtilityBrain(this, i, graph.Brains[i]);
                m_Brains[i].Interval = m_Schedule.GetInterval(graph.Brains[i]);
            }

            m_ScoreSource = new ScoreSource(this);
        }

        public UtilityGraphAsset Graph { get; }
        public IUtilityAgent Agent { get; }
        public IReadOnlyList<UtilityBrain> Brains => m_Brains;
        public int UtilityCount => m_Utilities.Length;

        /// <summary>The agent's random stream (phase offsets, weighted-random selectors).</summary>
        public Random Random { get; }

        /// <summary>Raised per brain whose winner changed, after all due brains have published.</summary>
        public event Action<UtilityBrain> DecisionChanged;

        public IUtility GetUtility(int index) => index >= 0 && index < m_Utilities.Length ? m_Utilities[index] : null;

        /// <summary>Latest breakdown of utility <paramref name="index"/>; overwritten on its next scoring.</summary>
        public UtilityScoreTrace GetUtilityTrace(int index) => m_UtilityTraces[index];

        public float GetLastUtilityScore(int index) => m_UtilityScores[index];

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
            IUtility utility = m_Utilities[index];
            float score = utility != null ? utility.Evaluate(requester, trace) : 0f;
            if (float.IsNaN(score))
                score = 0f;
            trace.Score = score;
            m_UtilityScores[index] = score;
            return score;
        }

        internal IUtilityScoreSource ScoreSourceFor(UtilityBrain requester)
        {
            m_ScoreSource.Requester = requester;
            return m_ScoreSource;
        }

        private sealed class ScoreSource : IUtilityScoreSource
        {
            private readonly UtilityBrainSet m_Set;
            public UtilityBrain Requester;

            public ScoreSource(UtilityBrainSet set) => m_Set = set;

            public float GetUtilityScore(int utilityIndex) => m_Set.ScoreUtility(utilityIndex, Requester);
        }
    }
}
