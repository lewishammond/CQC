using System;
using System.Collections.Generic;
using CQC.Game.Ship;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Props.CTF
{
    /// <summary>
    /// Switches the flag's area between solid and trigger, and reports which ship overlaps it while it is a trigger.
    /// Trigger mode tracks overlaps (<see cref="ShipEntered"/>/<see cref="ShipExited"/>); solid mode reports hits (<see cref="ShipContacted"/>).
    /// </summary>
    public class FlagTrigger : MonoBehaviour,
        PhysicsAreaCallbacks.IContactCallback,
        PhysicsAreaCallbacks.ITriggerCallback
    {
        [SerializeField] private PhysicsArea area;

        // A ship can have several areas inside the trigger at once, so count overlaps per ship.
        private readonly Dictionary<ShipMovement, int> m_Overlaps = new();
        private ShipMovement m_FirstShip;
        private readonly List<ShipMovement> m_Leaving = new();

        /// <summary>Raised when a ship starts overlapping the flag trigger (its first area enters).</summary>
        public event Action<ShipMovement> ShipEntered;

        /// <summary>Raised when a ship stops overlapping the flag trigger (its last area leaves, or the flag stops being a trigger).</summary>
        public event Action<ShipMovement> ShipExited;

        /// <summary>Raised when a ship hits the flag while it is solid (for example, a ship ramming a carried flag).</summary>
        public event Action<ShipMovement> ShipContacted;

        /// <summary>True while the flag's area is a trigger.</summary>
        private bool IsTrigger => area != null && area.activeDefinition.isTrigger;

        private void Reset() {
            area = GetComponent<PhysicsArea>();
        }

        private void Awake() {
            // The target is only accepted in Area mode (the prefab already has it; this guards other setups).
            area.callbackSource = PhysicsArea.CallbackSourceType.Area;
            area.callbackTarget = this;
        }

        /// <summary>Makes the flag's area a trigger (true) or a solid collider (false), with the matching events on.</summary>
        public void SetIsTrigger(bool isTrigger) {
            PhysicsShapeDefinition definition = area.definition;
            if (definition.isTrigger == isTrigger && IsTrigger == isTrigger)
                return;

            definition.isTrigger = isTrigger;
            definition.triggerEvents = isTrigger;
            definition.contactEvents = !isTrigger;
            area.definition = definition;
            area.ApplyDefinition();
            ForgetOverlaps();
        }

        /// <summary>Whether the flag has a collider at all. Without one it can't be touched or hit (hidden while respawning).</summary>
        public bool IsCollidable => area != null && area.enabled;

        /// <summary>Turns the flag's collider on or off. Off removes its shapes, so nothing can touch or hit it.</summary>
        public void SetCollidable(bool collidable) {
            if (area.enabled == collidable)
                return;
            area.enabled = collidable;
            ForgetOverlaps();
        }

        // Changing mode or removing the shapes can drop them without end events, so report every ship as gone and
        // start clean.
        private void ForgetOverlaps() {
            m_Leaving.Clear();
            m_Leaving.AddRange(m_Overlaps.Keys);
            m_Overlaps.Clear();
            m_FirstShip = null;
            foreach (ShipMovement ship in m_Leaving) {
                if (ship != null)
                    ShipExited?.Invoke(ship);
            }
            m_Leaving.Clear();
        }

        /// <summary>
        /// Gets a ship that is overlapping the flag right now.
        /// Always false while the flag is solid.
        /// </summary>
        public bool GetTriggerCollision(out ShipMovement ship) {
            ship = null;
            if (!IsTrigger)
                return false;

            if (m_FirstShip != null && m_Overlaps.ContainsKey(m_FirstShip)) {
                ship = m_FirstShip;
                return true;
            }

            // The remembered ship left or was destroyed; pick any ship that is still inside.
            m_FirstShip = null;
            foreach (KeyValuePair<ShipMovement, int> pair in m_Overlaps) {
                if (pair.Key == null)
                    continue;
                m_FirstShip = pair.Key;
                ship = pair.Key;
                return true;
            }

            return false;
        }

        public void OnTriggerBegin2D(PhysicsAreaCallbacks.TriggerBeginEvent beginEvent) {
            if (!IsTrigger || !TryGetShip(beginEvent.visitorArea, out ShipMovement ship))
                return;

            m_Overlaps.TryGetValue(ship, out int count);
            m_Overlaps[ship] = count + 1;
            if (m_FirstShip == null)
                m_FirstShip = ship;

            if (count == 0)
                ShipEntered?.Invoke(ship);
        }

        public void OnTriggerEnd2D(PhysicsAreaCallbacks.TriggerEndEvent endEvent) {
            if (!TryGetShip(endEvent.visitorArea, out ShipMovement ship) || !m_Overlaps.TryGetValue(ship, out int count))
                return;

            if (count <= 1) {
                m_Overlaps.Remove(ship);
                if (m_FirstShip == ship)
                    m_FirstShip = null;
                ShipExited?.Invoke(ship);
            }
            else {
                m_Overlaps[ship] = count - 1;
            }
        }

        // Solid-mode hits are reported as one-off events; they are not tracked as overlaps.
        public void OnContactBegin2D(PhysicsAreaCallbacks.ContactBeginEvent beginEvent) {
            if (IsTrigger)
                return;

            PhysicsArea visitor = beginEvent.areaA == area ? beginEvent.areaB : beginEvent.areaA;
            if (TryGetShip(visitor, out ShipMovement ship))
                ShipContacted?.Invoke(ship);
        }

        public void OnContactEnd2D(PhysicsAreaCallbacks.ContactEndEvent endEvent) { }

        private static bool TryGetShip(PhysicsArea visitor, out ShipMovement ship) {
            ship = null;
            if (visitor == null)
                return false;

            Transform source = visitor.resolvedPose != null ? visitor.resolvedPose.transform : visitor.transform;
            ship = source.GetComponentInParent<ShipMovement>();
            return ship != null;
        }
    }
}
