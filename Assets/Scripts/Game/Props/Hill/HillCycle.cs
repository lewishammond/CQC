using System;
using System.Collections.Generic;

namespace CQC.Game.Props.Hill
{
    /// <summary>What changed on one <see cref="HillCycle"/> step. Several can happen at once.</summary>
    [Flags]
    public enum HillCycleChange
    {
        None = 0,
        /// <summary>The previous hill was scored out and closed (<see cref="HillCycle.PreviousIndex"/>).</summary>
        Moved = 1,
        /// <summary>A new hill was picked; it is pending (locked) until its activation delay ends.</summary>
        Activated = 2,
        /// <summary>The current hill finished its activation delay and now scores.</summary>
        Live = 4,
    }

    /// <summary>
    /// Which hill is current in King of the Hill and how far through its life it is, as plain logic over marker indices
    /// so it can be tested without a scene. <see cref="HillRotation"/> runs one for the match's <see cref="HillZone"/>s.
    /// <para>
    /// Every picked hill starts pending for <see cref="ActivationDelay"/> seconds, then goes live. In
    /// <see cref="HillSelection.Random"/> a live hill moves once <see cref="MoveAfterSeconds"/> held seconds have been
    /// scored on it (by anyone, in total), to a random other hill; with a single hill it never moves.
    /// </para>
    /// </summary>
    public sealed class HillCycle
    {
        private readonly List<int> m_Indices = new();
        private System.Random m_Random;
        private float m_PendingElapsed;
        private float m_HeldSeconds;

        public HillSelection Selection { get; private set; } = HillSelection.Random;
        public float MoveAfterSeconds { get; private set; } = 25f;
        public float ActivationDelay { get; private set; } = 5f;

        /// <summary>Marker index of the current hill, or -1 before <see cref="Begin"/> or with no hills.</summary>
        public int CurrentIndex { get; private set; } = -1;

        /// <summary>Marker index of the hill that was current before the last move, or -1.</summary>
        public int PreviousIndex { get; private set; } = -1;

        /// <summary>True while the current hill waits out its activation delay.</summary>
        public bool IsPending { get; private set; }

        public bool HasHill => CurrentIndex >= 0;
        public bool IsLive => HasHill && !IsPending;

        /// <summary>0 = just picked, 1 = live.</summary>
        public float ActivationProgress => !HasHill ? 0f : !IsPending || ActivationDelay <= 0f ? 1f : Clamp01(m_PendingElapsed / ActivationDelay);

        /// <summary>Seconds left before a pending hill goes live; 0 once live.</summary>
        public float ActivationRemaining => IsPending ? Math.Max(0f, ActivationDelay - m_PendingElapsed) : 0f;

        /// <summary>Whether the current hill will ever move (Random with two or more hills).</summary>
        public bool CanMove => Selection == HillSelection.Random && m_Indices.Count > 1;

        /// <summary>Held seconds scored on the current hill so far.</summary>
        public float HeldSeconds => m_HeldSeconds;

        /// <summary>Share of the current hill's life left, 1 = fresh, 0 = moving; -1 when it never moves.</summary>
        public float LifeLeft01 => !CanMove || !HasHill ? -1f : MoveAfterSeconds <= 0f ? 0f : Clamp01(1f - m_HeldSeconds / MoveAfterSeconds);

        public void Configure(HillSelection selection, float moveAfterSeconds, float activationDelay)
        {
            Selection = selection;
            MoveAfterSeconds = Math.Max(0f, moveAfterSeconds);
            ActivationDelay = Math.Max(0f, activationDelay);
        }

        /// <summary>
        /// Picks the first hill from <paramref name="hillIndices"/> and starts its activation delay. Fixed takes the
        /// lowest index; Random any. Returns <see cref="HillCycleChange.Activated"/> (plus Live with no delay), or None
        /// when there are no hills.
        /// </summary>
        public HillCycleChange Begin(IReadOnlyList<int> hillIndices, System.Random random = null)
        {
            m_Random = random ?? new System.Random();
            m_Indices.Clear();
            if (hillIndices != null) {
                foreach (int index in hillIndices) {
                    if (!m_Indices.Contains(index))
                        m_Indices.Add(index);
                }
            }
            m_Indices.Sort();
            PreviousIndex = -1;
            CurrentIndex = -1;
            IsPending = false;
            if (m_Indices.Count == 0)
                return HillCycleChange.None;

            int first = Selection == HillSelection.Fixed ? m_Indices[0] : m_Indices[m_Random.Next(m_Indices.Count)];
            return Activate(first);
        }

        /// <summary>Forgets the hills; <see cref="CurrentIndex"/> goes back to -1. (Named Clear so static owners are cleaned up automatically.)</summary>
        public void Clear()
        {
            m_Indices.Clear();
            CurrentIndex = -1;
            PreviousIndex = -1;
            IsPending = false;
            m_HeldSeconds = 0f;
            m_PendingElapsed = 0f;
        }

        /// <summary>
        /// Advances by <paramref name="deltaTime"/>. <paramref name="heldSeconds"/> is how long the current hill was
        /// held (one scorer alone inside) during that time; ignored while pending.
        /// </summary>
        public HillCycleChange Step(float deltaTime, float heldSeconds)
        {
            if (!HasHill)
                return HillCycleChange.None;

            if (IsPending) {
                m_PendingElapsed += Math.Max(0f, deltaTime);
                if (m_PendingElapsed < ActivationDelay)
                    return HillCycleChange.None;
                IsPending = false;
                return HillCycleChange.Live;
            }

            if (heldSeconds <= 0f)
                return HillCycleChange.None;
            m_HeldSeconds += heldSeconds;
            if (!CanMove || m_HeldSeconds < MoveAfterSeconds)
                return HillCycleChange.None;

            PreviousIndex = CurrentIndex;
            return HillCycleChange.Moved | Activate(PickNext(CurrentIndex));
        }

        private HillCycleChange Activate(int index)
        {
            CurrentIndex = index;
            m_HeldSeconds = 0f;
            m_PendingElapsed = 0f;
            IsPending = ActivationDelay > 0f;
            return IsPending ? HillCycleChange.Activated : HillCycleChange.Activated | HillCycleChange.Live;
        }

        // Uniform over every hill but the current one.
        private int PickNext(int current)
        {
            int position = m_Indices.IndexOf(current);
            if (position < 0)
                return m_Indices[m_Random.Next(m_Indices.Count)];
            int pick = m_Random.Next(m_Indices.Count - 1);
            if (pick >= position)
                pick++;
            return m_Indices[pick];
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
