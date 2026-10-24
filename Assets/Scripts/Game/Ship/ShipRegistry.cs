using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Every enabled ship, for systems that need to look at all of them (AI sensors, homing, cameras). Ships add
    /// themselves in OnEnable and remove themselves in OnDisable. Index <see cref="All"/> with a for loop; don't keep it.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class ShipRegistry
    {
        private static readonly List<ShipMovement> s_Ships = new();

        public static IReadOnlyList<ShipMovement> All => s_Ships;

        /// <summary>Raised after a ship enables and joins <see cref="All"/>.</summary>
        public static event System.Action<ShipMovement> Registered;

        /// <summary>Raised after a ship disables and leaves <see cref="All"/>.</summary>
        public static event System.Action<ShipMovement> Unregistered;

        internal static void Register(ShipMovement ship)
        {
            if (s_Ships.Contains(ship))
                return;

            s_Ships.Add(ship);
            Registered?.Invoke(ship);
        }

        internal static void Unregister(ShipMovement ship)
        {
            if (s_Ships.Remove(ship))
                Unregistered?.Invoke(ship);
        }
    }
}
