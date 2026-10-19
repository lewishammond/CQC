using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// Everything bots know about the arena: registered ships (<see cref="AIAgent"/>), points of interest, the
    /// friend-or-foe rules and the bots themselves. One per play session, reached through <see cref="Current"/>;
    /// <see cref="BotDirector"/> steps it every physics step. Tests can build their own and call <see cref="Step"/>.
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class BotWorld
    {
        private static BotWorld s_Current;

        private readonly List<AIAgent> agents = new();
        private readonly List<PointOfInterest> points = new();
        private readonly List<BotAgent> bots = new();
        private AgentData[] snapshot = new AgentData[16];
        private int snapshotCount;
        private int nextAgentId = 1;
        private int nextBot;
        private float decisionBudget;

        /// <summary>The world for this play session (created on first use).</summary>
        public static BotWorld Current => s_Current ??= new BotWorld();

        /// <summary>Replaces <see cref="Current"/>, e.g. with a fresh world for a test.</summary>
        public static void SetCurrent(BotWorld world) => s_Current = world;

        private IAgentRelations relations = new FreeForAllRelations();

        /// <summary>Friend-or-foe rules; free for all unless a game mode sets its own.</summary>
        public IAgentRelations Relations
        {
            get => relations;
            set => relations = value ?? new FreeForAllRelations();
        }
        /// <summary>Time of the latest <see cref="Step"/>.</summary>
        public float Time { get; private set; }
        public IReadOnlyList<BotAgent> Bots => bots;
        public IReadOnlyList<PointOfInterest> Points => points;
        /// <summary>The latest snapshot of every registered agent.</summary>
        public ReadOnlySpan<AgentData> Agents => new(snapshot, 0, snapshotCount);
        public int AgentCount => snapshotCount;

        public void Register(AIAgent agent)
        {
            if (agent == null || agents.Contains(agent))
                return;
            if (agent.Id == 0)
                agent.Id = nextAgentId++;
            agents.Add(agent);
            RefreshSnapshot();
        }

        public void Unregister(AIAgent agent)
        {
            if (agents.Remove(agent))
                RefreshSnapshot();
        }

        public void AddPoint(PointOfInterest point)
        {
            if (point != null && !points.Contains(point))
                points.Add(point);
        }

        public void RemovePoint(PointOfInterest point) => points.Remove(point);

        internal void AddBot(BotAgent bot)
        {
            if (bot != null && !bots.Contains(bot))
                bots.Add(bot);
        }

        internal void RemoveBot(BotAgent bot) => bots.Remove(bot);

        public bool TryGetAgent(int id, out AgentData data)
        {
            for (int i = 0; i < snapshotCount; i++) {
                if (snapshot[i].Id == id) {
                    data = snapshot[i];
                    return true;
                }
            }
            data = default;
            return false;
        }

        public AIAgent GetAgentComponent(int id)
        {
            for (int i = 0; i < agents.Count; i++) {
                if (agents[i] != null && agents[i].Id == id)
                    return agents[i];
            }
            return null;
        }

        public AgentRelation RelationBetween(in AgentData from, in AgentData to) =>
            relations.Get(from, to);

        /// <summary>Re-reads every agent's position, velocity and health.</summary>
        public void RefreshSnapshot()
        {
            for (int i = agents.Count - 1; i >= 0; i--) {
                if (agents[i] == null)
                    agents.RemoveAt(i);
            }
            if (snapshot.Length < agents.Count)
                Array.Resize(ref snapshot, Mathf.NextPowerOfTwo(agents.Count));
            snapshotCount = agents.Count;
            for (int i = 0; i < agents.Count; i++)
                agents[i].Snapshot(ref snapshot[i]);
        }

        /// <summary>
        /// One physics step: refresh the snapshot, let bots whose turn it is think (spread out so they don't all
        /// think on the same step), then let every bot fly.
        /// </summary>
        public void Step(float time, float deltaTime)
        {
            Time = time;
            RefreshSnapshot();
            if (bots.Count == 0)
                return;

            // Budget enough decisions for every bot's rate, plus one, so a late bot catches up next step.
            float decisionsPerStep = 0f;
            for (int i = 0; i < bots.Count; i++)
                decisionsPerStep += bots[i].DecisionRate * deltaTime;
            decisionBudget = Mathf.Min(decisionBudget + decisionsPerStep, Mathf.Ceil(decisionsPerStep) + 1f);

            int count = bots.Count;
            for (int n = 0; n < count && decisionBudget >= 1f; n++) {
                var bot = bots[(nextBot + n) % count];
                if (bot != null && bot.IsDecisionDue(time)) {
                    bot.Think(time);
                    decisionBudget -= 1f;
                }
            }
            nextBot = (nextBot + 1) % count;

            for (int i = 0; i < bots.Count; i++) {
                if (bots[i] != null)
                    bots[i].Fly(time, deltaTime);
            }
        }
    }
}
