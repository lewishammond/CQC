using System;
using System.Collections.Generic;
using UnityEngine;
using CQC.Game.AI.Utility.Definitions;

namespace CQC.Game.AI.Utility.Runtime
{
    public enum TickOffsetMode
    {
        /// <summary>Random phase per Start, seeded from the clock and the agent. Staggers agents.</summary>
        TimeBased,
        /// <summary>Random phase from <see cref="UtilitySchedule.FixedSeed"/>; reproducible runs.</summary>
        Fixed,
        /// <summary>No phase offset: every brain evaluates on its first frame.</summary>
        None,
    }

    /// <summary>Per-agent override of one brain's tick interval.</summary>
    [Serializable]
    public struct BrainTickOverride
    {
        public UtilityBrainId Brain;
        [Min(0f)] public float Interval;
    }

    /// <summary>Per-agent tick-rate settings layered over the graph's per-brain intervals.</summary>
    [Serializable]
    public sealed class UtilitySchedule
    {
        [SerializeField] private TickOffsetMode offsetMode = TickOffsetMode.TimeBased;
        [Tooltip("Seed used when Offset Mode is Fixed. Also seeds the brain set's Random.")]
        [SerializeField] private int fixedSeed = 1;
        [Tooltip("Multiplies every interval. 2 halves the evaluation rate (e.g. a cheaper tier for weaker AI).")]
        [SerializeField, Min(0f)] private float tickRateScale = 1f;
        [SerializeField] private List<BrainTickOverride> overrides = new();

        public TickOffsetMode OffsetMode
        {
            get => offsetMode;
            set => offsetMode = value;
        }

        public int FixedSeed
        {
            get => fixedSeed;
            set => fixedSeed = value;
        }

        public float TickRateScale
        {
            get => tickRateScale;
            set => tickRateScale = Mathf.Max(0f, value);
        }

        public List<BrainTickOverride> Overrides => overrides;

        public float GetInterval(BrainDefinition brain)
        {
            float interval = brain.TickInterval;
            foreach (BrainTickOverride entry in overrides)
            {
                if (entry.Brain != null && entry.Brain == brain.Id)
                {
                    interval = entry.Interval;
                    break;
                }
            }
            return interval * tickRateScale;
        }

        /// <summary>Seed for the agent's random stream; <paramref name="salt"/> separates agents started together.</summary>
        public int CreateSeed(int salt) =>
            offsetMode == TickOffsetMode.Fixed ? fixedSeed : unchecked(Environment.TickCount ^ (salt * 486187739));
    }
}
