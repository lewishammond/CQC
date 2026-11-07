using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Props.Hill;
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
}
