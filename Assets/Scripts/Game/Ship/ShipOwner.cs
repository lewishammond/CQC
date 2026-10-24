using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Identifies a ship in kill reports. Player ships carry their player id; any other ship (bots, dummies) is given
    /// a unique id the first time it is needed, so every ship can be credited and blamed the same way.
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class ShipOwner : MonoBehaviour
    {
        /// <summary>Id of a ship that has none: environmental or unknown sources.</summary>
        public const int NoOwner = 0;

        /// <summary>Player ids are small; every other ship counts up from here so it never collides with a player.</summary>
        public const int FirstNonPlayerId = 100;

        private static int s_NextNonPlayerId = FirstNonPlayerId;

        /// <summary>A fresh id for a ship that is not a player's, such as a bot.</summary>
        public static int AllocateNonPlayerId() => s_NextNonPlayerId++;

        public int ShipId { get; private set; } = NoOwner;

        /// <summary>The id of <paramref name="ship"/> (or whichever of its parents or children carries one); <see cref="NoOwner"/> when none.</summary>
        public static int IdOf(GameObject ship)
        {
            if (ship == null)
                return NoOwner;

            var owner = ship.GetComponentInParent<ShipOwner>();
            if (owner == null)
                owner = ship.GetComponentInChildren<ShipOwner>(true);
            return owner != null ? owner.ShipId : NoOwner;
        }

        /// <summary>Gives <paramref name="ship"/> the id <paramref name="shipId"/>, replacing any earlier one.</summary>
        public static void Assign(GameObject ship, int shipId)
        {
            if (!ship.TryGetComponent(out ShipOwner owner))
                owner = ship.AddComponent<ShipOwner>();
            owner.ShipId = shipId;
        }
    }
}
