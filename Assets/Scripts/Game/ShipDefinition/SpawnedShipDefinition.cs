using UnityEngine;

namespace CQC.Game.ShipDefinition
{
    /// <summary>
    /// Remembers which definition a spawned ship was made from, for anything that shows that ship later, such as the
    /// results screen's ship previews.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpawnedShipDefinition : MonoBehaviour
    {
        public IShipDefinition Definition { get; set; }

        public static IShipDefinition Of(GameObject ship)
            => ship != null && ship.TryGetComponent(out SpawnedShipDefinition spawned) ? spawned.Definition : null;
    }
}
