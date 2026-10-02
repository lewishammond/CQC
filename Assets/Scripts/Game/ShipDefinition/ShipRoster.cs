using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CQC.Game.ShipDefinition
{
    /// <summary>
    /// The ships players can choose between in the join menu, in browse order. Ships are picked from a
    /// <see cref="ShipDatabase"/>; the inspector lists the database's ships to toggle on and off.
    /// </summary>
    [CreateAssetMenu(fileName = "ShipRoster", menuName = "CQC/Ship/Ship Roster")]
    public partial class ShipRoster : ScriptableObject
    {
        [Tooltip("Ships can only be added to the roster from this database.")]
        [SerializeField] private ShipDatabase database;
        [SerializeField] private List<ShipDefinition> ships = new();

        public ShipDatabase Database => database;
        public int Count => ships.Count;
        public ShipDefinition this[int index] => ships[index];
        public IReadOnlyList<ShipDefinition> Ships => ships;

        /// <summary>Index of the ship in the roster, or -1 when it isn't in it (or is null).</summary>
        public int IndexOf(IShipDefinition ship) => ship is ShipDefinition definition ? ships.IndexOf(definition) : -1;

        /// <summary>Wraps any index (including negatives) into [0, count). Returns 0 for an empty roster.</summary>
        public static int Wrap(int index, int count)
        {
            if (count <= 0)
                return 0;

            return ((index % count) + count) % count;
        }

        private void OnValidate()
        {
            var seen = new HashSet<ShipDefinition>();
            ships.RemoveAll(ship => ship == null
                                    || !seen.Add(ship)
                                    || (database != null && !database.Ships.Contains(ship)));
        }
    }
}
