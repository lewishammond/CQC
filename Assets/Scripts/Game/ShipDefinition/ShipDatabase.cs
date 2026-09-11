using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.ShipDefinition
{
    [CreateAssetMenu(fileName = "ShipDB", menuName = "CQC/Ship/ShipDB", order = 0)]
    public class ShipDatabase : ScriptableObject
    {
        [SerializeField] private List<ShipDefinition> ships = new();

        public IReadOnlyList<ShipDefinition> Ships => ships;
    }
}
