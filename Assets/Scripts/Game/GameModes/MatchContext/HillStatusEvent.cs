namespace CQC.Game.GameModes
{
    /// <summary>What just happened to a hill (King of the Hill).</summary>
    public enum HillStatus
    {
        /// <summary>A hill was picked as the next hill. It is visible but locked until its activation delay ends.</summary>
        Activated,
        /// <summary>The picked hill finished its activation delay and can now be held for points.</summary>
        Live,
        /// <summary>One scorer (pilot, or team in team modes) is now alone in the hill and scoring.</summary>
        Captured,
        /// <summary>Rival scorers are inside together; nobody scores.</summary>
        Contested,
        /// <summary>The hill emptied; nobody holds it.</summary>
        Neutral,
        /// <summary>The hill was scored out and is closing; another hill is about to be activated.</summary>
        Moving,
    }

    /// <summary>A hill changed state. Ship ids are ship owner ids, or negative when no ship is involved.</summary>
    public readonly struct HillStatusEvent
    {
        public readonly HillStatus Status;
        /// <summary>The hill's marker index.</summary>
        public readonly int HillIndex;
        /// <summary>A ship of the scorer now holding the hill (Captured); on Contested the scorer that held it just before
        /// it was contested; otherwise negative.</summary>
        public readonly int HolderShipId;
        /// <summary>A ship of the scorer that held the hill before this change (Captured, Contested, Neutral, Moving), or negative.</summary>
        public readonly int PreviousHolderShipId;

        public HillStatusEvent(HillStatus status, int hillIndex, int holderShipId = -1, int previousHolderShipId = -1)
        {
            Status = status;
            HillIndex = hillIndex;
            HolderShipId = holderShipId;
            PreviousHolderShipId = previousHolderShipId;
        }
    }

    /// <summary>
    /// Raised every physics step for each ship inside a held hill, with the step's length, so stats can time every
    /// pilot's hold. A scorer with several ships inside (teammates) gets one event per ship; exactly one of them has
    /// <see cref="IsLead"/> set, and scoring rules credit only that one so the scorer gains the step once. Never raised
    /// while the hill is contested, pending or inactive.
    /// </summary>
    public readonly struct HillHeldEvent
    {
        public readonly int ShipId;
        public readonly int HillIndex;
        /// <summary>Seconds held this step.</summary>
        public readonly float Seconds;
        /// <summary>True for the one ship per holding scorer per step that scoring credits (the scorer's first ship inside).</summary>
        public readonly bool IsLead;

        public HillHeldEvent(int shipId, int hillIndex, float seconds, bool isLead = true)
        {
            ShipId = shipId;
            HillIndex = hillIndex;
            Seconds = seconds;
            IsLead = isLead;
        }
    }
}
