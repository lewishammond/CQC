using CQC.Game.GameModes;

namespace CQC.Game.Loading.Editor
{
    /// <summary>Starts a match on a level scene from editor tools, through the same path as the Start Level toolbar.</summary>
    public static class LevelPlayLauncher
    {
        public const int DefaultBotCount = StartLevelToolbar.DefaultBotCount;

        /// <summary>Raised whenever play availability may have changed (play started, entered, refused or ended).</summary>
        public static event System.Action PlayStateChanged;

        internal static void RaisePlayStateChanged() => PlayStateChanged?.Invoke();

        /// <summary>True when an implemented game mode lists a map variant for <paramref name="scenePath"/>.</summary>
        public static bool CanPlay(string scenePath) => StartLevelToolbar.CanPlayScene(scenePath);

        /// <summary>
        /// Enters play mode on <paramref name="scenePath"/> with <paramref name="humans"/> players and
        /// <paramref name="bots"/> bots, in <paramref name="mode"/> when it supports the map. False when it can't start.
        /// </summary>
        public static bool Play(string scenePath, int humans = 1, int bots = DefaultBotCount, GameModeDescription mode = null) =>
            StartLevelToolbar.PlayScene(scenePath, humans, bots, mode);
    }
}
