using System;
using System.Collections.Generic;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Props.Hill;
using CQC.Game.Ship;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>Which hills <see cref="CurrentHillTarget"/> lists.</summary>
    public enum HillPhaseFilter
    {
        /// <summary>The current hill, pending or live.</summary>
        PendingOrLive,
        /// <summary>Only while it is live (scoring).</summary>
        LiveOnly,
        /// <summary>Only while it is pending (locked): pre-position.</summary>
        PendingOnly,
    }

    /// <summary>The current hill, for a utility's For Each: fly to it, hold it, wait at it.</summary>
    [Serializable, UtilityTargetSource("Modes/KOTH/Current Hill", "The current hill (pending or live, per Phase).")]
    public sealed class CurrentHillTarget : IUtilityTargetSource
    {
        public HillPhaseFilter Phase = HillPhaseFilter.PendingOrLive;

        public void GetTargets(IUtilityBrain brain, List<Object> targets)
        {
            HillZone hill = Phase switch {
                HillPhaseFilter.LiveOnly => HillIntel.Live,
                HillPhaseFilter.PendingOnly => HillIntel.Pending,
                _ => HillIntel.Current,
            };
            if (hill != null)
                targets.Add(HillIntel.Objective(hill));
        }
    }

    /// <summary>
    /// Known hostile ships in (or just outside) the current hill, for a utility's For Each: the ones to shoot out or
    /// chase off so we can score.
    /// </summary>
    [Serializable, UtilityTargetSource("Modes/KOTH/Hostiles In Hill", "Known enemy ships in (or near) the current hill.")]
    public sealed class HostilesInHillTarget : IUtilityTargetSource
    {
        [Min(0f), Tooltip("Also list hostiles this many metres outside the hill's edge (closing in).")]
        public float Margin = 6f;

        public void GetTargets(IUtilityBrain brain, List<Object> targets)
        {
            HillZone hill = HillIntel.Current;
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            if (hill == null || perception == null)
                return;
            ShipMovement self = HillIntel.SelfOf(brain);
            IReadOnlyList<ShipContact> contacts = perception.Contacts;
            for (int i = 0; i < contacts.Count; i++) {
                if (contacts[i].Source != null && KothContacts.IsHostileNearHill(contacts[i], self, hill, Margin))
                    targets.Add(contacts[i].Source);
            }
        }
    }
}
