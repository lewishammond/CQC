using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Finds a ship's mechanics by button or type, so AI and UI can ask "is my boost ready?" without knowing the
    /// component. Lives on the ship root; mechanics anywhere below it are found.
    /// </summary>
    public sealed class ShipMechanics : MonoBehaviour
    {
        private readonly List<IShipMechanic> mechanics = new();
        private bool collected;

        public IReadOnlyList<IShipMechanic> All
        {
            get
            {
                Collect();
                return mechanics;
            }
        }

        public bool TryGet(ShipButton button, out IShipMechanic mechanic)
        {
            Collect();
            for (int i = 0; i < mechanics.Count; i++) {
                if (mechanics[i].Button == button) {
                    mechanic = mechanics[i];
                    return true;
                }
            }
            mechanic = null;
            return false;
        }

        public bool TryGet<T>(out T mechanic) where T : class, IShipMechanic
        {
            Collect();
            for (int i = 0; i < mechanics.Count; i++) {
                if (mechanics[i] is T match) {
                    mechanic = match;
                    return true;
                }
            }
            mechanic = null;
            return false;
        }

        /// <summary>Re-scans the ship, e.g. after a mechanic component was added at runtime.</summary>
        public void Refresh()
        {
            collected = false;
            Collect();
        }

        private void Awake() => Collect();

        private void Collect()
        {
            if (collected)
                return;
            collected = true;
            mechanics.Clear();
            GetComponentsInChildren(true, mechanics);
        }
    }
}
