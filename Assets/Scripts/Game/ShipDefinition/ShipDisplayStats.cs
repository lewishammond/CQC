using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace CQC.Game.ShipDefinition
{
    /// <summary>
    /// 0-10 ratings shown in the ship browser. Baked in the Editor from each ship's real gameplay profiles,
    /// rated against every other ship in the database (see ShipStatRater). Do not edit by hand.
    /// </summary>
    [Serializable]
    public struct ShipDisplayStats
    {
        public const int MaxValue = 10;
        public const int Count = 6;

        [Range(0, MaxValue)] public int speed;
        [Range(0, MaxValue)] public int agility;
        [FormerlySerializedAs("damage")]
        [Range(0, MaxValue)] public int dps;
        [Range(0, MaxValue)] public int hp;
        [Range(0, MaxValue)] public int shield;
        [Range(0, MaxValue)] public int energy;

        /// <summary>Rating by bar index: speed, agility, dps, hp, shield, energy.</summary>
        public int this[int index]
        {
            readonly get => index switch
            {
                0 => speed,
                1 => agility,
                2 => dps,
                3 => hp,
                4 => shield,
                _ => energy,
            };
            set
            {
                switch (index)
                {
                    case 0: speed = value; break;
                    case 1: agility = value; break;
                    case 2: dps = value; break;
                    case 3: hp = value; break;
                    case 4: shield = value; break;
                    default: energy = value; break;
                }
            }
        }
    }
}
