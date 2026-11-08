using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Playlists.Save
{
    /// <summary>The platform's <see cref="IPlaylistWorkshop"/>, or null on builds without one (no ENABLE_STEAM).</summary>
    [AutoStaticsCleanup]
    public static partial class PlaylistWorkshop
    {
        private static IPlaylistWorkshop s_Current;

        public static IPlaylistWorkshop Current => s_Current;

        /// <summary>The workshop when it can be used right now, else null.</summary>
        public static IPlaylistWorkshop Available => s_Current != null && s_Current.IsAvailable ? s_Current : null;

        /// <summary>Called by a platform assembly at startup.</summary>
        public static void Register(IPlaylistWorkshop workshop) => s_Current = workshop;
    }
}
