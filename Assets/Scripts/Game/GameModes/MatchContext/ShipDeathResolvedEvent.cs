namespace CQC.Game.GameModes
{
    /// <summary>
    /// What happens to a ship that died: whether it comes back, and when. Raised when the respawn sequence starts,
    /// which is a short observe window after the death (none for instant respawns).
    /// </summary>
    public readonly struct ShipDeathResolvedEvent
    {
        public readonly int VictimId;
        /// <summary>Who made the kill; <see cref="PlayerKilledEvent.NoKiller"/> for walls and other accidents.</summary>
        public readonly int KillerId;
        /// <summary>False when the ship is out for the rest of the match (e.g. no lives left).</summary>
        public readonly bool WillRespawn;
        /// <summary>Seconds from this event to respawn; 0 for instant or when it won't respawn.</summary>
        public readonly float DelaySeconds;
        /// <summary>The <c>Time.time</c> the ship comes back.</summary>
        public readonly float RespawnTime;

        public ShipDeathResolvedEvent(int victimId, int killerId, bool willRespawn, float delaySeconds, float respawnTime)
        {
            VictimId = victimId;
            KillerId = killerId;
            WillRespawn = willRespawn;
            DelaySeconds = delaySeconds;
            RespawnTime = respawnTime;
        }

        public bool IsInstant => WillRespawn && DelaySeconds <= 0f;
    }
}
