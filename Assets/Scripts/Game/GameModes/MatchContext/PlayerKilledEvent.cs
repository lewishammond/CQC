namespace CQC.Game.GameModes
{
    public readonly struct PlayerKilledEvent
    {
        /// <summary>Killer id used for suicides and environmental deaths. Player ids start at 1.</summary>
        public const int NoKiller = 0;

        public readonly int VictimId;
        public readonly int KillerId;

        public PlayerKilledEvent(int victimId, int killerId)
        {
            VictimId = victimId;
            KillerId = killerId;
        }

        public bool IsSuicide => KillerId == NoKiller || KillerId == VictimId;
    }
}
