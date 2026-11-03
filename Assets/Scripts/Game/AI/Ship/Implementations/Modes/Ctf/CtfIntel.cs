using CQC.Game.Props.CTF;
using CQC.Game.Ship;
using CQC.Game.Teams;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// What a bot knows about Capture the Flag: its own and the enemy's base and flag, who carries what, and the targets
    /// to hand the pilot for each. All of it is what players see on the HUD. Static and allocation-free after the first
    /// lookup of each flag or base.
    /// </summary>
    public static class CtfIntel
    {
        /// <summary>The team of the bot that owns <paramref name="owner"/>; None outside team modes.</summary>
        public static TeamId TeamOf(GameObject owner) => ShipTeam.Of(owner);

        public static FlagBase OwnBase(GameObject owner) => BaseOf(TeamOf(owner));

        public static FlagBase EnemyBase(GameObject owner)
        {
            TeamId team = TeamOf(owner);
            return team == TeamId.None ? null : BaseOf(TeamIds.Other(team));
        }

        /// <summary>The flag this bot defends; null if there is none.</summary>
        public static FlagState OwnFlag(GameObject owner) => FlagOf(OwnBase(owner));

        /// <summary>The flag this bot wants to steal; null if there is none.</summary>
        public static FlagState EnemyFlag(GameObject owner) => FlagOf(EnemyBase(owner));

        /// <summary>True when <paramref name="owner"/>'s ship is towing the enemy flag.</summary>
        public static bool IsCarrying(GameObject owner)
        {
            FlagState flag = EnemyFlag(owner);
            return flag != null && flag.Phase == FlagPhase.Carried && IsShip(flag.Carrier, owner);
        }

        /// <summary>True when a teammate (not this bot) is towing the enemy flag.</summary>
        public static bool TeammateCarrying(GameObject owner, out ShipMovement carrier)
        {
            FlagState flag = EnemyFlag(owner);
            carrier = flag != null && flag.Phase == FlagPhase.Carried ? flag.Carrier : null;
            if (carrier == null || IsShip(carrier, owner))
            {
                carrier = null;
                return false;
            }
            return true;
        }

        /// <summary>The enemy ship towing our flag, or null.</summary>
        public static ShipMovement EnemyCarrier(GameObject owner)
        {
            FlagState flag = OwnFlag(owner);
            return flag != null && flag.Phase == FlagPhase.Carried ? flag.Carrier : null;
        }

        /// <summary>The flag as a target the pilot can fly to. Null when there is no flag.</summary>
        public static FlagObjective Objective(FlagState flag)
        {
            if (flag == null)
                return null;
            if (!flag.TryGetComponent(out FlagObjective objective))
                objective = flag.gameObject.AddComponent<FlagObjective>();
            if (objective.Flag != flag)
                objective.Bind(flag, null);
            return objective;
        }

        /// <summary>The base as a target the pilot can fly to. Null when there is no base.</summary>
        public static FlagObjective Objective(FlagBase flagBase)
        {
            if (flagBase == null)
                return null;
            if (!flagBase.TryGetComponent(out FlagObjective objective))
                objective = flagBase.gameObject.AddComponent<FlagObjective>();
            if (objective.Base != flagBase)
                objective.Bind(null, flagBase);
            return objective;
        }

        /// <summary>Where the flag is: its carrier's tow position, where it was dropped, or its base.</summary>
        public static Vector2 PositionOf(FlagState flag) => flag == null ? Vector2.zero
            : flag.Phase == FlagPhase.Respawning ? flag.BasePosition
            : (Vector2)flag.transform.position;

        private static FlagBase BaseOf(TeamId team) => team == TeamId.None ? null : FlagBase.Of(team);

        private static FlagState FlagOf(FlagBase flagBase) => flagBase != null ? flagBase.Flag : null;

        private static bool IsShip(ShipMovement ship, GameObject owner)
            => ship != null && owner != null && (ship.gameObject == owner || ship.transform.IsChildOf(owner.transform)
                                                  || owner.transform.IsChildOf(ship.transform));
    }
}
