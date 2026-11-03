using System;
using System.Collections.Generic;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Props.CTF;
using CQC.Game.Ship;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>The enemy flag while it can be grabbed (at its base or dropped), for a utility's For Each.</summary>
    [Serializable, UtilityTargetSource("Modes/CTF/Enemy Flag", "The enemy flag, while it is at its base or dropped (so it can be grabbed).")]
    public sealed class EnemyFlagTarget : IUtilityTargetSource
    {
        [Tooltip("List it whatever its phase (carried and respawning too).")]
        public bool AnyPhase;

        public void GetTargets(IUtilityBrain brain, List<Object> targets)
        {
            FlagState flag = CtfIntel.EnemyFlag(brain.Agent.Owner);
            if (flag != null && (AnyPhase || flag.Phase == FlagPhase.AtBase || flag.Phase == FlagPhase.Dropped))
                targets.Add(CtfIntel.Objective(flag));
        }
    }

    /// <summary>Our own flag while it lies dropped (touch it to send it home), for a utility's For Each.</summary>
    [Serializable, UtilityTargetSource("Modes/CTF/Own Flag", "Our flag, while it lies dropped in the arena (touch it to return it).")]
    public sealed class OwnFlagTarget : IUtilityTargetSource
    {
        [Tooltip("List it whatever its phase.")]
        public bool AnyPhase;

        public void GetTargets(IUtilityBrain brain, List<Object> targets)
        {
            FlagState flag = CtfIntel.OwnFlag(brain.Agent.Owner);
            if (flag != null && (AnyPhase || flag.Phase == FlagPhase.Dropped))
                targets.Add(CtfIntel.Objective(flag));
        }
    }

    /// <summary>Our base: where a carried enemy flag is scored, and what defenders guard.</summary>
    [Serializable, UtilityTargetSource("Modes/CTF/Own Base", "Our flag base (score here, defend here).")]
    public sealed class OwnBaseTarget : IUtilityTargetSource
    {
        public void GetTargets(IUtilityBrain brain, List<Object> targets)
        {
            FlagBase flagBase = CtfIntel.OwnBase(brain.Agent.Owner);
            if (flagBase != null)
                targets.Add(CtfIntel.Objective(flagBase));
        }
    }

    /// <summary>The enemy base.</summary>
    [Serializable, UtilityTargetSource("Modes/CTF/Enemy Base", "The enemy's flag base.")]
    public sealed class EnemyBaseTarget : IUtilityTargetSource
    {
        public void GetTargets(IUtilityBrain brain, List<Object> targets)
        {
            FlagBase flagBase = CtfIntel.EnemyBase(brain.Agent.Owner);
            if (flagBase != null)
                targets.Add(CtfIntel.Objective(flagBase));
        }
    }

    /// <summary>
    /// The enemy ship carrying our flag. Lists the ship itself when this AI has it as a contact (so shooting and
    /// threat nodes work on it), otherwise our flag, which is towed right behind the carrier and visible on the HUD.
    /// </summary>
    [Serializable, UtilityTargetSource("Modes/CTF/Enemy Carrier", "The enemy ship carrying our flag (or the flag it tows, when we can't see the ship).")]
    public sealed class EnemyCarrierTarget : IUtilityTargetSource
    {
        public void GetTargets(IUtilityBrain brain, List<Object> targets)
        {
            ShipMovement carrier = CtfIntel.EnemyCarrier(brain.Agent.Owner);
            if (carrier == null)
                return;
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            if (perception == null || perception.TryGet(carrier, out _))
                targets.Add(carrier);
            else
                targets.Add(CtfIntel.Objective(CtfIntel.OwnFlag(brain.Agent.Owner)));
        }
    }

    /// <summary>The enemy flag while a teammate tows it: the anchor escorts fly around.</summary>
    [Serializable, UtilityTargetSource("Modes/CTF/Friendly Carrier", "The enemy flag while a teammate is towing it (escort it home).")]
    public sealed class FriendlyCarrierTarget : IUtilityTargetSource
    {
        public void GetTargets(IUtilityBrain brain, List<Object> targets)
        {
            if (CtfIntel.TeammateCarrying(brain.Agent.Owner, out _))
                targets.Add(CtfIntel.Objective(CtfIntel.EnemyFlag(brain.Agent.Owner)));
        }
    }
}
