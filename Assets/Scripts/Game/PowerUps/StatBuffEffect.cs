using System;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.PowerUps
{
    /// <summary>
    /// A power-up that changes ship stats for its duration: each entry adds to a <see cref="ShipStat"/> and then multiplies
    /// it. Speed Boost, Heal, Shield Boost and Weapon Energy are assets of this type in <c>Assets/Data/PowerUps/Effects/</c>.
    /// </summary>
    [CreateAssetMenu(fileName = "StatBuff", menuName = "CQC/Power-Ups/Stat Buff", order = -880)]
    public sealed class StatBuffEffect : PowerUpEffect
    {
        [Serializable]
        public struct Modifier
        {
            public ShipStat stat;
            [Tooltip("Added to the stat first. 0 = no change.")]
            public float add;
            [Tooltip("Then the stat is multiplied by this. 1 = no change.")]
            public float multiply;

            public Modifier(ShipStat stat, float add, float multiply)
            {
                this.stat = stat;
                this.add = add;
                this.multiply = multiply;
            }
        }

        [SerializeField] private Modifier[] modifiers = Array.Empty<Modifier>();

        public Modifier[] Modifiers => modifiers;

        public override bool Affects(ShipStat stat)
        {
            if (modifiers == null)
                return false;
            foreach (Modifier modifier in modifiers)
            {
                if (modifier.stat == stat)
                    return true;
            }
            return false;
        }

        public override void OnStart(in PowerUpTarget target)
        {
            if (target.Stats == null || modifiers == null)
                return;
            foreach (Modifier modifier in modifiers)
                target.Stats.Add(this, modifier.stat, modifier.add, modifier.multiply);
        }

        public override void OnEnd(in PowerUpTarget target)
        {
            if (target.Stats != null)
                target.Stats.RemoveAll(this);
        }

        /// <summary>Test setup only.</summary>
        internal void SetModifiersForTests(params Modifier[] values) => modifiers = values;
    }
}
