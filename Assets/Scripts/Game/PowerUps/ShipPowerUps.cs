using System;
using CQC.Game.Lifecycle;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.PowerUps
{
    /// <summary>
    /// The power-up effects running on one ship. <see cref="TryApply"/> starts an effect (or refreshes / extends it per its
    /// <see cref="RepickupPolicy"/>); each ticks down and ends on its own, and all of them end when the ship dies. Works the
    /// same for players and bots. Read <see cref="Count"/> and the indexer each frame for timers; the events mark the moments.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShipPowerUps : MonoBehaviour, IRespawnable
    {
        /// <summary>Most effects one ship can run at once.</summary>
        public const int Capacity = 8;

        /// <summary>One running effect.</summary>
        public readonly struct Active
        {
            public readonly PowerUpEffect Effect;
            /// <summary>Seconds left.</summary>
            public readonly float Remaining;
            /// <summary>Seconds it had when it last started, refreshed or extended.</summary>
            public readonly float Total;

            public Active(PowerUpEffect effect, float remaining, float total)
            {
                Effect = effect;
                Remaining = remaining;
                Total = total;
            }

            /// <summary>Time left as a share of <see cref="Total"/>: 1 just started, 0 about to end.</summary>
            public float Remaining01 => Total > 0f ? Mathf.Clamp01(Remaining / Total) : 0f;
        }

        private readonly Active[] m_Active = new Active[Capacity];
        private PowerUpTarget m_Target;
        private bool m_HasTarget;
        private bool m_Dead;

        /// <summary>An effect started on this ship.</summary>
        public event Action<PowerUpEffect> EffectStarted;

        /// <summary>An effect that was already running was collected again and refreshed or extended.</summary>
        public event Action<PowerUpEffect> EffectRefreshed;

        /// <summary>An effect ran out, or the ship died.</summary>
        public event Action<PowerUpEffect> EffectEnded;

        /// <summary>Number of running effects.</summary>
        public int Count { get; private set; }

        /// <summary>Running effect <paramref name="index"/>, oldest first.</summary>
        public Active this[int index] =>
            (uint)index < (uint)Count ? m_Active[index] : throw new ArgumentOutOfRangeException(nameof(index));

        private bool IsDead => m_Dead || (Target.Health != null && Target.Health.IsDead);

        private PowerUpTarget Target
        {
            get
            {
                if (!m_HasTarget)
                {
                    m_Target = new PowerUpTarget(this, GetComponentInParent<ShipStatModifiers>(), GetComponentInParent<ShipHealth>());
                    m_HasTarget = true;
                }
                return m_Target;
            }
        }

        /// <summary>True while <paramref name="effect"/> runs on this ship.</summary>
        public bool IsActive(PowerUpEffect effect) => IndexOf(effect) >= 0;

        /// <summary>Starts <paramref name="effect"/>, or refreshes / extends it when it is already running. False while the
        /// ship is dead, or when <see cref="Capacity"/> different effects already run.</summary>
        public bool TryApply(PowerUpEffect effect)
        {
            if (effect == null || IsDead)
                return false;

            int index = IndexOf(effect);
            if (index >= 0)
            {
                Active current = m_Active[index];
                float remaining = effect.Repickup == RepickupPolicy.Extend ? current.Remaining + effect.Duration : effect.Duration;
                m_Active[index] = new Active(effect, remaining, remaining);
                EffectRefreshed?.Invoke(effect);
                return true;
            }

            if (Count >= Capacity)
                return false;

            m_Active[Count++] = new Active(effect, effect.Duration, effect.Duration);
            effect.OnStart(Target);
            EffectStarted?.Invoke(effect);
            return true;
        }

        /// <summary>Ends every running effect now.</summary>
        public void EndAll()
        {
            for (int i = Count - 1; i >= 0; i--)
                End(i);
        }

        private void Update() => Tick(Time.deltaTime);

        /// <summary>Counts every effect down by <paramref name="deltaTime"/> and ends the ones that run out.</summary>
        internal void Tick(float deltaTime)
        {
            PowerUpTarget target = Target;
            for (int i = Count - 1; i >= 0; i--)
            {
                Active current = m_Active[i];
                float remaining = current.Remaining - deltaTime;
                m_Active[i] = new Active(current.Effect, remaining, current.Total);
                current.Effect.OnTick(target, deltaTime);
                if (remaining <= 0f)
                    End(i);
            }
        }

        void IRespawnable.OnDied()
        {
            m_Dead = true;
            EndAll();
        }

        void IRespawnable.OnRespawned() => m_Dead = false;

        // Undo stat changes and the like, but don't announce it: listeners may already be gone.
        private void OnDestroy()
        {
            for (int i = Count - 1; i >= 0; i--)
                End(i, notify: false);
        }

        private int IndexOf(PowerUpEffect effect)
        {
            for (int i = 0; i < Count; i++)
            {
                if (m_Active[i].Effect == effect)
                    return i;
            }
            return -1;
        }

        // Keeps the rest in order so HUD rows don't jump around.
        private void End(int index, bool notify = true)
        {
            PowerUpEffect effect = m_Active[index].Effect;
            Count--;
            for (int i = index; i < Count; i++)
                m_Active[i] = m_Active[i + 1];
            m_Active[Count] = default;

            if (effect == null)
                return;
            effect.OnEnd(Target);
            if (notify)
                EffectEnded?.Invoke(effect);
        }
    }
}
