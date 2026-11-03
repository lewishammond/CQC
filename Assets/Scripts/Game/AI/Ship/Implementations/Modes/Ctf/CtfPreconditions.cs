using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Props.CTF;
using CQC.Game.Ship;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>Which flag a CTF node asks about.</summary>
    public enum CtfFlag
    {
        /// <summary>The flag we defend.</summary>
        Own,
        /// <summary>The flag we steal.</summary>
        Enemy,
    }

    /// <summary>Passes while this AI is towing the enemy flag.</summary>
    [Serializable, UtilityPrecondition("Modes/CTF/Is Carrying Flag", "We are towing the enemy flag.")]
    public sealed class IsCarryingFlag : IPrecondition
    {
        [Tooltip("Pass when we are NOT carrying it.")]
        public bool Invert;

        public bool IsMet(IUtilityBrain brain) => CtfIntel.IsCarrying(brain.Agent.Owner) != Invert;
    }

    /// <summary>Passes while a teammate (not us) is towing the enemy flag.</summary>
    [Serializable, UtilityPrecondition("Modes/CTF/Teammate Carrying Flag", "A teammate is towing the enemy flag.")]
    public sealed class TeammateCarryingFlag : IPrecondition
    {
        public bool IsMet(IUtilityBrain brain) => CtfIntel.TeammateCarrying(brain.Agent.Owner, out _);
    }

    /// <summary>Passes while the chosen flag is in the chosen phase.</summary>
    [Serializable, UtilityPrecondition("Modes/CTF/Flag Phase Is", "The chosen flag is at base / carried / dropped / respawning.")]
    public sealed class FlagPhaseIs : IPrecondition
    {
        public CtfFlag Flag = CtfFlag.Own;
        public FlagPhase Phase = FlagPhase.AtBase;

        [Tooltip("Pass when the flag is in any OTHER phase.")]
        public bool Invert;

        public bool IsMet(IUtilityBrain brain)
        {
            FlagState flag = Flag == CtfFlag.Own ? CtfIntel.OwnFlag(brain.Agent.Owner) : CtfIntel.EnemyFlag(brain.Agent.Owner);
            return flag != null && (flag.Phase == Phase) != Invert;
        }
    }

    /// <summary>Passes when the target being scored carries a flag (a carrier ship, or a flag being towed).</summary>
    [Serializable, UtilityPrecondition("Modes/CTF/Target Is Flag Carrier", "The target is a ship towing a flag (or a towed flag).")]
    public sealed class TargetIsFlagCarrier : TargetPrecondition<Object>
    {
        protected override bool IsMet(IUtilityBrain brain, Object target)
        {
            if (target is FlagObjective objective)
                return objective.Flag != null && objective.Flag.Phase == FlagPhase.Carried;
            ShipMovement ship = target as ShipMovement;
            if (ship == null && target is Component component)
                ship = component.GetComponentInParent<ShipMovement>();
            if (ship == null)
                return false;
            return Carries(CtfIntel.OwnFlag(brain.Agent.Owner), ship) || Carries(CtfIntel.EnemyFlag(brain.Agent.Owner), ship);
        }

        private static bool Carries(FlagState flag, ShipMovement ship)
            => flag != null && flag.Phase == FlagPhase.Carried && flag.Carrier == ship;
    }

    /// <summary>Passes in a match that has flag bases (Capture the Flag).</summary>
    [Serializable, UtilityPrecondition("Modes/CTF/Flags In Play", "The level has flag bases (a Capture the Flag match).")]
    public sealed class FlagsInPlay : IPrecondition
    {
        public bool IsMet(IUtilityBrain brain) => FlagBase.All.Count > 0 && CtfIntel.OwnBase(brain.Agent.Owner) != null;
    }
}
