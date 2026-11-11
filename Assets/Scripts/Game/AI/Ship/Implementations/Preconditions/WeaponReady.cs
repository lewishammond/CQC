using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Passes when the primary weapon would fire this instant: the spacing since the last shot has passed and there is
    /// charge for another one.
    /// </summary>
    [Serializable, UtilityPrecondition("Ship/Weapons/Weapon Ready", "Our primary weapon can fire right now (shot spacing passed, charge for a shot).")]
    public sealed class WeaponReady : IPrecondition
    {
        [Tooltip("Also pass while the shot spacing has this many seconds left, so the brain can commit just before it is ready.")]
        public float Leeway = 0.1f;

        [Tooltip("Pass when the weapon is NOT ready instead.")]
        public bool Not;

        public bool IsMet(IUtilityBrain brain)
        {
            AIShipPilot pilot = brain.Agent.GetCachedComponent<AIShipPilot>();
            IShipArmament armament = pilot != null && pilot.Pilot != null ? pilot.Pilot.Armament : null;
            bool ready = armament != null && armament.PrimaryProjectileSpeed > 0f && armament.PrimaryHasEnergyForShot
                         && armament.PrimarySecondsUntilReady <= Leeway;
            return ready != Not;
        }
    }
}
