using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.ShipDefinition
{
    [CreateAssetMenu(fileName = "ShipDB", menuName = "CQC/Ship/Ship Database", order = -978)]
    public class ShipDatabase : ScriptableObject
    {
        [SerializeField] private List<ShipDefinition> ships = new();

        /// <summary>Every ship in the database, including ones not available in the current release.</summary>
        public IReadOnlyList<ShipDefinition> AllShips => ships;

        /// <summary>Ships available in the current release (Demo builds hide non-demo ships).</summary>
        public IReadOnlyList<ShipDefinition> Ships
        {
            get
            {
#if CQC_DEMO
                return ships.FindAll(ship => ship != null && ship.IsAvailableInCurrentRelease);
#else
                return ships;
#endif
            }
        }
    }
}
