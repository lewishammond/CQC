using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CQC.Game.Menu.MainMenu.Steam
{
    /// <summary>
    /// Opens the store page in the Steam overlay, where "Add to your wishlist" is one click. Declines when Steam isn't
    /// running or the overlay is off, so <see cref="StorePages"/> falls back to the browser. Uses Steam's flat C API
    /// directly: Platform Toolkit owns the Steam client, so the interop wrappers aren't initialised.
    /// </summary>
    public sealed class SteamStorePage : IStorePage
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX || UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
        private const string Library = "libsteam_api";
#else
        private const string Library = "steam_api64";
#endif

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SteamAPI_SteamUtils_v011();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SteamAPI_SteamFriends_v018();

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SteamAPI_ISteamUtils_IsOverlayEnabled(IntPtr self);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void SteamAPI_ISteamFriends_ActivateGameOverlayToStore(IntPtr self, uint appId, int flag);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => StorePages.RegisterPlatform(new SteamStorePage());

        public bool TryOpen(StorePageInfo info)
        {
            if (info.SteamAppId == 0)
                return false;
            try {
                var utils = SteamAPI_SteamUtils_v011();
                var friends = SteamAPI_SteamFriends_v018();
                if (utils == IntPtr.Zero || friends == IntPtr.Zero || !SteamAPI_ISteamUtils_IsOverlayEnabled(utils))
                    return false;
                SteamAPI_ISteamFriends_ActivateGameOverlayToStore(friends, info.SteamAppId, 0);
                return true;
            } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) {
                return false;
            }
        }
    }
}
