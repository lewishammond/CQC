using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>A snapshot of one ship in the arena, refreshed once per physics step.</summary>
    public struct AgentData
    {
        /// <summary>Stable id while the agent is registered; 0 means "no agent".</summary>
        public int Id;
        public Vector2 Position;
        public Vector2 Velocity;
        /// <summary>Unit vector the nose points along.</summary>
        public Vector2 Forward;
        public float Radius;
        /// <summary>0..1, or 1 for things without health.</summary>
        public float Health01;
        /// <summary>Not dead and its GameObject is active.</summary>
        public bool Alive;
        /// <summary>0 = no team (free for all).</summary>
        public int Team;
    }

    /// <summary>How one agent regards another.</summary>
    public enum AgentRelation
    {
        Self,
        Ally,
        Neutral,
        Hostile,
    }

    /// <summary>
    /// Decides friend or foe. Game modes with teams can swap in their own via <see cref="BotWorld.Relations"/>.
    /// </summary>
    public interface IAgentRelations
    {
        AgentRelation Get(in AgentData from, in AgentData to);
    }

    /// <summary>Everyone is an enemy, except agents sharing a non-zero team.</summary>
    public sealed class FreeForAllRelations : IAgentRelations
    {
        public AgentRelation Get(in AgentData from, in AgentData to)
        {
            if (from.Id == to.Id)
                return AgentRelation.Self;
            if (from.Team != 0 && from.Team == to.Team)
                return AgentRelation.Ally;
            return AgentRelation.Hostile;
        }
    }
}
