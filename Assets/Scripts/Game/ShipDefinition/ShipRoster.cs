using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CQC.Game.ShipDefinition
{
    /// <summary>
    /// The ships players can choose between in the join menu, in browse order. Ships are picked from a
    /// <see cref="ShipDatabase"/>; the inspector lists the database's ships to toggle on and off.
    /// </summary>
    [CreateAssetMenu(fileName = "ShipRoster", menuName = "CQC/Ship/Ship Roster", order = 5001)]
    public partial class ShipRoster : ScriptableObject
    {
        [Tooltip("Ships can only be added to the roster from this database.")]
        [SerializeField] private ShipDatabase database;
        [SerializeField] private List<ShipDefinition> ships = new();

        // Ships available in the current release; Demo builds drop non-demo ships.
        private List<ShipDefinition> available;

        public ShipDatabase Database => database;
        public int Count => Available.Count;
        public ShipDefinition this[int index] => Available[index];
        public IReadOnlyList<ShipDefinition> Ships => Available;

        private List<ShipDefinition> Available
            => available ??= ships.FindAll(ship => ship != null && ship.IsAvailableInCurrentRelease);

        /// <summary>Index of the ship in the roster, or -1 when it isn't in it (or is null).</summary>
        public int IndexOf(IShipDefinition ship) => ship is ShipDefinition definition ? Available.IndexOf(definition) : -1;

        /// <summary>Wraps any index (including negatives) into [0, count). Returns 0 for an empty roster.</summary>
        public static int Wrap(int index, int count)
        {
            if (count <= 0)
                return 0;

            return ((index % count) + count) % count;
        }

        private void OnEnable() => available = null;

        private void OnValidate()
        {
            available = null;
            var seen = new HashSet<ShipDefinition>();
            ships.RemoveAll(ship => ship == null
                                    || !seen.Add(ship)
                                    || (database != null && !database.AllShips.Contains(ship)));
        }
    }
}
