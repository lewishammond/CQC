using System;
using System.Collections.Generic;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Props.CTF;
using CQC.Game.Ship;
using CQC.Game.Teams;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// How far the enemy carrying our flag still has to fly to score, in metres. Small = they're about to capture,
    /// so wire it through a falling curve to make hunting the carrier urgent. Reads <see cref="NoCarrier"/> when nobody
    /// carries our flag.
    /// </summary>
    [Serializable, UtilityValueProvider("Modes/CTF/Enemy Carrier Distance To Capture",
         "How far the enemy towing our flag is from scoring it. Small = urgent.", Unit = "m", Min = 0f, Max = 80f)]
    public sealed class EnemyCarrierDistanceToCapture : ShipValueProvider
    {
        public const float NoCarrier = 1000f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            ShipMovement carrier = CtfIntel.EnemyCarrier(brain.Agent.Owner);
            FlagBase theirBase = CtfIntel.EnemyBase(brain.Agent.Owner);
            if (carrier == null || theirBase == null)
                return NoCarrier;
            return Mathf.Max(0f, Vector2.Distance(carrier.Position, theirBase.Position) - theirBase.CaptureRadius);
        }
    }

    /// <summary>How far our flag is from its base in metres (0 while home or respawning).</summary>
    [Serializable, UtilityValueProvider("Modes/CTF/Own Flag Distance From Base",
         "How far our flag has been taken from our base.", Unit = "m", Min = 0f, Max = 80f)]
    public sealed class OwnFlagDistanceFromBase : ShipValueProvider
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            FlagState flag = CtfIntel.OwnFlag(brain.Agent.Owner);
            if (flag == null || flag.Phase == FlagPhase.AtBase || flag.Phase == FlagPhase.Respawning)
                return 0f;
            return Vector2.Distance(CtfIntel.PositionOf(flag), flag.BasePosition);
        }
    }

    /// <summary>Seconds until the chosen dropped flag returns home by itself (0 unless it is dropped).</summary>
    [Serializable, UtilityValueProvider("Modes/CTF/Dropped Flag Return Time Left",
         "Seconds until the dropped flag goes home by itself.", Unit = "s", Min = 0f, Max = 10f)]
    public sealed class DroppedFlagReturnTimeLeft : ShipValueProvider
    {
        public CtfFlag Flag = CtfFlag.Own;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            FlagState flag = Flag == CtfFlag.Own ? CtfIntel.OwnFlag(brain.Agent.Owner) : CtfIntel.EnemyFlag(brain.Agent.Owner);
            return flag != null ? flag.ReturnSecondsLeft : 0f;
        }
    }

    /// <summary>Distance from us to our base in metres.</summary>
    [Serializable, UtilityValueProvider("Modes/CTF/Distance To Own Base", "How far we are from our base.",
         Unit = "m", Min = 0f, Max = 80f)]
    public sealed class DistanceToOwnBase : ShipValueProvider
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            FlagBase flagBase = CtfIntel.OwnBase(brain.Agent.Owner);
            return flagBase != null ? Vector2.Distance(pilot.Self.Position, flagBase.Position) : 0f;
        }
    }

    /// <summary>
    /// How many known hostile ships are within <see cref="Radius"/> of our base. Raise defending with it.
    /// </summary>
    [Serializable, UtilityValueProvider("Modes/CTF/Hostiles Near Own Base",
         "How many enemy ships we know of near our base.", Unit = "ships", Min = 0f, Max = 3f)]
    public sealed class HostilesNearOwnBase : ShipValueProvider
    {
        [Min(0f)] public float Radius = 25f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            FlagBase flagBase = CtfIntel.OwnBase(brain.Agent.Owner);
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            if (flagBase == null || perception == null)
                return 0f;

            int count = 0;
            float radiusSq = Radius * Radius;
            IReadOnlyList<ShipContact> contacts = perception.Contacts;
            for (int i = 0; i < contacts.Count; i++)
            {
                ShipContact contact = contacts[i];
                if (!contact.IsTeammate && (contact.LastSeen.Position - flagBase.Position).sqrMagnitude <= radiusSq)
                    count++;
            }
            return count;
        }
    }

    /// <summary>
    /// How many teammates are closer than us to the target being scored. 0 = we're the nearest, so the job is ours;
    /// wire it through a falling curve on objective utilities and roles spread out on their own (one grabs, one
    /// escorts, one defends) without anyone handing them out.
    /// </summary>
    [Serializable, UtilityValueProvider("Modes/Teammates Closer To Target",
         "How many teammates are nearer the target than us. 0 = it's our job.", Unit = "ships", Min = 0f, Max = 3f)]
    public sealed class TeammatesCloserToTarget : ShipTargetValue
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            GameObject owner = brain.Agent.Owner;
            TeamId team = ShipTeam.Of(owner);
            if (team == TeamId.None)
                return 0f;

            float ours = (pilot.Self.Position - target.Position).sqrMagnitude;
            int closer = 0;
            IReadOnlyList<ShipMovement> ships = ShipRegistry.All;
            for (int i = 0; i < ships.Count; i++)
            {
                ShipMovement ship = ships[i];
                if (ship == null || !ship.IsTrackable || ship.gameObject == owner || ShipTeam.Of(ship.gameObject) != team)
                    continue;
                if ((ship.Position - target.Position).sqrMagnitude < ours)
                    closer++;
            }
            return closer;
        }
    }
}
