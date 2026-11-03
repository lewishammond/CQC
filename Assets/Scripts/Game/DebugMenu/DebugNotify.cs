namespace CQC.Game.DebugMenu
{
    /// <summary>
    /// Durations and message prefixes for extDebug notifications (<c>DN.Notify</c>). Pick a tier by how much
    /// the message matters, and a prefix by the area it comes from, so the on-screen log reads consistently.
    /// </summary>
    public static class DebugNotify
    {
        // Durations, in seconds. A negative duration stays until it is replaced.
        public const float Brief = 1f;        // routine join, ready and leave events
        public const float Standard = 2f;     // milestones such as everyone ready
        public const float Detail = 3f;       // setup and configuration steps
        public const float Warning = 10f;     // failures the developer needs to read
        public const float Persistent = -1f;  // live status, replaced by the next update

        // Message prefixes, one per area.
        public const string SplitScreen = "Split-screen: ";
        public const string Loading = "Loading: ";
    }
}
