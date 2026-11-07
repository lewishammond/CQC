using System;
using System.Collections.Generic;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Props.Hill;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// How far we are from the edge of the current hill (pending or live), in metres; 0 inside. Wire it through a falling
    /// curve so the pull to the hill stays strong from anywhere. Reads <see cref="NoHill"/> with no hill.
    /// </summary>
    [Serializable, UtilityValueProvider("Modes/KOTH/Distance To Hill",
         "How far we are from the current hill's edge (0 inside).", Unit = "m", Min = 0f, Max = 80f)]
    public sealed class DistanceToHill : ShipValueProvider
    {
        public const float NoHill = 1000f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            HillZone hill = HillIntel.Current;
            if (hill == null)
                return NoHill;
            return Mathf.Max(0f, Vector2.Distance(pilot.Self.Position, hill.Position) - hill.Radius);
        }
    }

    /// <summary>
    /// How many known hostile ships are inside the current hill (plus <see cref="Margin"/>): the ones stopping us from
    /// scoring, or about to. Raise clearing the hill with it.
    /// </summary>
    [Serializable, UtilityValueProvider("Modes/KOTH/Hostiles In Hill",
         "How many enemy ships we know of in (or just outside) the current hill.", Unit = "ships", Min = 0f, Max = 3f)]
    public sealed class HostilesInHill : ShipValueProvider
    {
        [Min(0f), Tooltip("Also count hostiles this many metres outside the hill's edge.")]
        public float Margin = 4f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
            => KothContacts.CountHostilesNearHill(brain, Margin);
    }

    /// <summary>Share of the current hill's life left before it moves, 1 = fresh, 0 = about to move. 1 when it never moves.</summary>
    [Serializable, UtilityValueProvider("Modes/KOTH/Hill Life Left",
         "How much of the hill's life is left before it moves (1 = fresh; 1 when it never moves).", Min = 0f, Max = 1f)]
    public sealed class HillLifeLeft : IUtilityValueProvider
    {
        public float GetValue(IUtilityBrain brain)
        {
            float life = HillIntel.LifeLeft;
            return life < 0f ? 1f : life;
        }
    }

    /// <summary>Contact lookups around the hill, shared by values and targets.</summary>
    internal static class KothContacts
    {
        public static int CountHostilesNearHill(IUtilityBrain brain, float margin)
        {
            HillZone hill = HillIntel.Current;
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            if (hill == null || perception == null)
                return 0;
            ShipMovement self = HillIntel.SelfOf(brain);
            int count = 0;
            IReadOnlyList<ShipContact> contacts = perception.Contacts;
            for (int i = 0; i < contacts.Count; i++) {
                if (IsHostileNearHill(contacts[i], self, hill, margin))
                    count++;
            }
            return count;
        }

        public static bool IsHostileNearHill(in ShipContact contact, ShipMovement self, HillZone hill, float margin)
        {
            if (contact.IsTeammate)
                return false;
            float reach = hill.Radius + margin;
            if ((contact.LastSeen.Position - hill.Position).sqrMagnitude > reach * reach)
                return false;
            ShipMovement ship = contact.Source as ShipMovement;
            if (ship == null && contact.Source is Component component)
                ship = component.GetComponentInParent<ShipMovement>();
            return ship == null || !HillZone.SameSide(self, ship);
        }
    }
}
