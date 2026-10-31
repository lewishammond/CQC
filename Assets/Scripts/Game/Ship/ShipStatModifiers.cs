using System;
using System.Collections.Generic;
using CQC.Game.Lifecycle;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>A ship value that buffs (power-ups, pads, mutators) can change. Append new values at the end.</summary>
    public enum ShipStat
    {
        TopSpeed,
        Acceleration,
        DriftMaxSpeed,
        /// <summary>Hull health per second on top of the profile's regen; it ignores the regen delay.</summary>
        HullRegenPerSecond,
        ShieldCapacity,
        ShieldRechargeRate,
        ShieldRechargeDelay,
        WeaponRechargeRate,
        WeaponShotCost,
    }

    /// <summary>
    /// Temporary changes to a ship's stats. A source (a power-up, a pad) adds entries with <see cref="Add"/> and takes them
    /// back with <see cref="RemoveAll"/>; ship systems read <see cref="Get"/>, which gives <c>(base + Σadd) × Πmul</c>.
    /// Totals are worked out when the entries change, so reads are cheap. Everything is cleared when the ship dies.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShipStatModifiers : MonoBehaviour, IRespawnable
    {
        private struct Entry
        {
            public object Source;
            public ShipStat Stat;
            public float Add;
            public float Multiply;
        }

        private readonly List<Entry> m_Entries = new(16);
        private readonly float[] m_Add = new float[Enum.GetValues(typeof(ShipStat)).Length];
        private readonly float[] m_Multiply = new float[Enum.GetValues(typeof(ShipStat)).Length];
        private bool m_TotalsReady;

        /// <summary>Raised whenever entries are added or removed.</summary>
        public event Action Changed;

        /// <summary>Number of entries from every source.</summary>
        public int Count => m_Entries.Count;

        /// <summary>Adds <paramref name="add"/> to <paramref name="stat"/> and then multiplies it by <paramref name="multiply"/>,
        /// until <paramref name="source"/> is removed.</summary>
        public void Add(object source, ShipStat stat, float add, float multiply)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            m_Entries.Add(new Entry { Source = source, Stat = stat, Add = add, Multiply = multiply });
            Recalculate();
        }

        /// <summary>Removes every entry <paramref name="source"/> added. Returns how many were removed.</summary>
        public int RemoveAll(object source)
        {
            int removed = 0;
            for (int i = m_Entries.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(m_Entries[i].Source, source))
                    continue;
                m_Entries.RemoveAt(i);
                removed++;
            }

            if (removed > 0)
                Recalculate();
            return removed;
        }

        /// <summary>Removes every entry from every source.</summary>
        public void Clear()
        {
            if (m_Entries.Count == 0)
                return;
            m_Entries.Clear();
            Recalculate();
        }

        /// <summary><paramref name="baseValue"/> with every entry for <paramref name="stat"/> applied.</summary>
        public float Get(ShipStat stat, float baseValue)
        {
            if (!m_TotalsReady)
                Recalculate(notify: false);
            return (baseValue + m_Add[(int)stat]) * m_Multiply[(int)stat];
        }

        void IRespawnable.OnDied() => Clear();

        void IRespawnable.OnRespawned()
        {
        }

        private void Recalculate(bool notify = true)
        {
            for (int i = 0; i < m_Add.Length; i++)
            {
                m_Add[i] = 0f;
                m_Multiply[i] = 1f;
            }

            foreach (Entry entry in m_Entries)
            {
                m_Add[(int)entry.Stat] += entry.Add;
                m_Multiply[(int)entry.Stat] *= entry.Multiply;
            }

            m_TotalsReady = true;
            if (notify)
                Changed?.Invoke();
        }
    }
}
