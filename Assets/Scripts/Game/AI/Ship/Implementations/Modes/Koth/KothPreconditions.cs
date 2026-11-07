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
    /// <summary>Passes while we are inside the current hill (pending or live).</summary>
    [Serializable, UtilityPrecondition("Modes/KOTH/In Hill", "We are inside the current hill.")]
    public sealed class InHill : IPrecondition
    {
        [Tooltip("Pass when we are NOT inside it.")]
        public bool Invert;

        public bool IsMet(IUtilityBrain brain) => HillIntel.IsInHill(HillIntel.SelfOf(brain)) != Invert;
    }

    /// <summary>Passes while rivals share the live hill and nobody scores.</summary>
    [Serializable, UtilityPrecondition("Modes/KOTH/Hill Contested", "Rivals share the live hill; nobody scores.")]
    public sealed class HillContested : IPrecondition
    {
        [Tooltip("Pass when it is NOT contested.")]
        public bool Invert;

        public bool IsMet(IUtilityBrain brain) => HillIntel.IsContested != Invert;
    }

    /// <summary>Passes while our side (us, or our team) holds the live hill alone.</summary>
    [Serializable, UtilityPrecondition("Modes/KOTH/Hill Held By Me", "Our side holds the live hill and scores.")]
    public sealed class HillHeldByMe : IPrecondition
    {
        [Tooltip("Pass when our side does NOT hold it.")]
        public bool Invert;

        public bool IsMet(IUtilityBrain brain) => HillIntel.HeldByMe(HillIntel.SelfOf(brain)) != Invert;
    }

    /// <summary>Passes while another side holds the live hill alone.</summary>
    [Serializable, UtilityPrecondition("Modes/KOTH/Hill Held By Other", "Another side holds the live hill and scores.")]
    public sealed class HillHeldByOther : IPrecondition
    {
        [Tooltip("Pass when nobody else holds it.")]
        public bool Invert;

        public bool IsMet(IUtilityBrain brain) => HillIntel.HeldByOther(HillIntel.SelfOf(brain)) != Invert;
    }

    /// <summary>Passes while the current hill is live (scoring).</summary>
    [Serializable, UtilityPrecondition("Modes/KOTH/Hill Live", "The current hill is live and scores.")]
    public sealed class HillLive : IPrecondition
    {
        [Tooltip("Pass when there is NO live hill.")]
        public bool Invert;

        public bool IsMet(IUtilityBrain brain) => (HillIntel.Live != null) != Invert;
    }

    /// <summary>Passes while the next hill is shown but still locked by its activation delay.</summary>
    [Serializable, UtilityPrecondition("Modes/KOTH/Hill Pending", "The next hill is shown but still locked.")]
    public sealed class HillPending : IPrecondition
    {
        [Tooltip("Pass when there is NO pending hill.")]
        public bool Invert;

        public bool IsMet(IUtilityBrain brain) => (HillIntel.Pending != null) != Invert;
    }

    /// <summary>Passes in a match with hills (King of the Hill).</summary>
    [Serializable, UtilityPrecondition("Modes/KOTH/Hills In Play", "The level has hills (a King of the Hill match).")]
    public sealed class HillsInPlay : IPrecondition
    {
        public bool IsMet(IUtilityBrain brain) => HillZone.All.Count > 0;
    }

    /// <summary>
    /// Passes when we should wait at the staging ring outside the live hill instead of diving in: we are outside it and
    /// either two of our side are already in it (don't send the whole team), two or more rivals are (crowded: pick
    /// them off as they come and go), or we are wounded and a rival holds it (wait for a better moment). Reads the hill's occupants, which players see too.
    /// </summary>
    [Serializable, UtilityPrecondition("Modes/KOTH/Stage Outside Hill",
         "We are outside the live hill and it already holds two of our side or two or more rivals.")]
    public sealed class StageOutsideHill : IPrecondition
    {
        public const int MaxAlliesInside = 2;
        public const int Crowd = 2;
        /// <summary>Below this much health a bot won't jump into a hill a rival is holding; it waits outside to ambush.</summary>
        public const float WoundedHealth = 0.5f;

        public bool IsMet(IUtilityBrain brain) => ShouldStageNow(HillIntel.SelfOf(brain));

        /// <summary>The rule itself, also re-checked by <see cref="StageAtHill"/> so a bad gate can't strand bots outside.</summary>
        public static bool ShouldStageNow(ShipMovement self)
        {
            HillZone hill = HillIntel.Live;
            if (hill == null || self == null)
                return false;
            int allies = 0, rivals = 0;
            IReadOnlyList<ShipMovement> occupants = hill.Occupants;
            for (int i = 0; i < occupants.Count; i++)
            {
                ShipMovement ship = occupants[i];
                if (ship == null || ship == self)
                    continue;
                if (HillZone.SameSide(self, ship))
                    allies++;
                else
                    rivals++;
            }
            bool inside = hill.IsInside(self);
            if (!inside && rivals >= 1 && self.Health01 < WoundedHealth)
                return true;
            return HillGeometry.ShouldStage(inside, allies, rivals, MaxAlliesInside, Crowd);
        }
    }
}
