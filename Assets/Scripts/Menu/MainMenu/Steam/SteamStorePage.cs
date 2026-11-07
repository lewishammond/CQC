using System;
using Unity.Steam.Interop;
using UnityEngine;

namespace CQC.Game.Menu.MainMenu.Steam
{
    /// <summary>
    /// Opens the store page in the Steam overlay, where "Add to your wishlist" is one click. Declines when Steam isn't
    /// running or the overlay is off, so <see cref="StorePages"/> falls back to the browser.
    /// </summary>
    public sealed class SteamStorePage : IStorePage
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => StorePages.RegisterPlatform(new SteamStorePage());

        public bool TryOpen(StorePageInfo info)
        {
            if (info.SteamAppId == 0)
                return false;
            try {
                if (!SteamUtils.IsOverlayEnabled()) // Throws when the Steam client isn't initialised.
                    return false;
                SteamFriends.ActivateGameOverlayToStore(new AppId_t(info.SteamAppId), EOverlayToStoreFlag.k_EOverlayToStoreFlag_None);
                return true;
            } catch (Exception) { // No Steam client or library: let the browser fallback handle it.
                return false;
            }
        }
    }
}
