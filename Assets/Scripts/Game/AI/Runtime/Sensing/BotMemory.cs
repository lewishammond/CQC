using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>What a bot remembers about one other ship.</summary>
    public struct MemoryRecord
    {
        public int AgentId;
        public AgentRelation Relation;
        /// <summary>When it was first seen this time round.</summary>
        public float FirstSeen;
        public float LastSeen;
        /// <summary>The bot can't act on the record before this time (its reaction time).</summary>
        public float KnownAt;
        public Vector2 LastPosition;
        public Vector2 LastVelocity;
        public float Health01;
        public float Radius;
        /// <summary>Seen on the latest look.</summary>
        public bool Visible;

        /// <summary>Where the bot believes the ship is now: last seen position, carried on by its last velocity.</summary>
        public readonly Vector2 EstimatePosition(float time, float maxExtrapolation = 1.5f) =>
            LastPosition + LastVelocity * Mathf.Min(time - LastSeen, maxExtrapolation);

        public readonly bool IsKnown(float time) => time >= KnownAt;
    }

    /// <summary>
    /// A bot's memory of other ships: fixed size, no allocations. Ships it can't see are remembered for
    /// <see cref="BotSkill.MemorySpan"/> seconds; newly seen ones only count after <see cref="BotSkill.ReactionTime"/>.
    /// </summary>
    public sealed class BotMemory
    {
        public const int Capacity = 16;

        private readonly MemoryRecord[] records = new MemoryRecord[Capacity];
        private int count;

        public int Count => count;
        public ref MemoryRecord this[int index] => ref records[index];

        public int IndexOf(int agentId)
        {
            for (int i = 0; i < count; i++) {
                if (records[i].AgentId == agentId)
                    return i;
            }
            return -1;
        }

        /// <summary>Marks every record unseen before a new look.</summary>
        public void BeginLook()
        {
            for (int i = 0; i < count; i++)
                records[i].Visible = false;
        }

        /// <summary>Records seeing <paramref name="agent"/> now.</summary>
        public void See(in AgentData agent, AgentRelation relation, float time, float reactionTime)
        {
            int index = IndexOf(agent.Id);
            if (index < 0) {
                if (count == Capacity)
                    index = Oldest();
                else
                    index = count++;
                records[index] = new MemoryRecord {
                    AgentId = agent.Id,
                    FirstSeen = time,
                    KnownAt = time + reactionTime,
                };
            }

            ref var record = ref records[index];
            record.Relation = relation;
            record.LastSeen = time;
            record.LastPosition = agent.Position;
            record.LastVelocity = agent.Velocity;
            record.Health01 = agent.Health01;
            record.Radius = agent.Radius;
            record.Visible = true;
        }

        /// <summary>Drops ships unseen for longer than <paramref name="memorySpan"/>, and any no longer alive in <paramref name="world"/>.</summary>
        public void Forget(float time, float memorySpan, BotWorld world)
        {
            for (int i = count - 1; i >= 0; i--) {
                bool expired = !records[i].Visible && time - records[i].LastSeen > memorySpan;
                bool gone = world != null && (!world.TryGetAgent(records[i].AgentId, out var agent) || !agent.Alive);
                if (expired || gone)
                    RemoveAt(i);
            }
        }

        /// <summary>0..1: 1 when visible, fading to 0 as the memory gets old.</summary>
        public float Confidence(int index, float time, float memorySpan)
        {
            ref var record = ref records[index];
            if (record.Visible)
                return 1f;
            return memorySpan > 0f ? Mathf.Clamp01(1f - (time - record.LastSeen) / memorySpan) : 0f;
        }

        public void Clear() => count = 0;

        private void RemoveAt(int index)
        {
            count--;
            records[index] = records[count];
        }

        private int Oldest()
        {
            int oldest = 0;
            for (int i = 1; i < count; i++) {
                if (records[i].LastSeen < records[oldest].LastSeen)
                    oldest = i;
            }
            return oldest;
        }
    }
}
