using System;
using UnityEngine;

namespace CQC.Game.ShipDefinition
{
    /// <summary>
    /// Authored 0-10 ratings shown in the ship browser. Not derived from gameplay profiles.
    /// </summary>
    [Serializable]
    public struct ShipDisplayStats
    {
        public const int MaxValue = 10;

        [Range(0, MaxValue)] public int speed;
        [Range(0, MaxValue)] public int agility;
        [Range(0, MaxValue)] public int damage;
        [Range(0, MaxValue)] public int fireRate;
        [Range(0, MaxValue)] public int hp;
    }
}
