using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>
    /// Picks how to open the store page: the platform's overlay when one registered itself (e.g. Steam), otherwise the
    /// browser.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class StorePages
    {
        private static IStorePage s_Platform;
        [NoAutoStaticsCleanup] private static readonly IStorePage s_Fallback = new UrlStorePage();

        /// <summary>Called by a platform assembly at startup to open the page in its own overlay.</summary>
        public static void RegisterPlatform(IStorePage page) => s_Platform = page;

        public static bool Open(StorePageInfo info) =>
            (s_Platform != null && s_Platform.TryOpen(info)) || s_Fallback.TryOpen(info);
    }
}
