using System;

namespace CQC.Game.Release
{
    /// <summary>Which builds a piece of content (game mode, map) can be played in.</summary>
    [Flags]
    public enum ReleaseFlags
    {
        None = 0,
        // 1 << 0 was Development; editor and development builds now count as the Full Game.
        Demo = 1 << 1,
        FullGame = 1 << 2,
    }

    public static class CurrentRelease
    {
        /// <summary>The release this build is: Demo when CQC_DEMO is defined, otherwise the Full Game.</summary>
        public static ReleaseFlags Flags
        {
            get
            {
#if CQC_DEMO
                return ReleaseFlags.Demo;
#else
                return ReleaseFlags.FullGame;
#endif
            }
        }

        /// <summary>True when content allowed in <paramref name="allowed"/> can be played in this build.</summary>
        public static bool Allows(ReleaseFlags allowed) => (allowed & Flags) != 0;

        /// <summary>Player-facing name of this build, e.g. for "Not available in Demo".</summary>
        public static string DisplayName => Flags == ReleaseFlags.Demo ? "Demo" : "Full Game";
    }
}
