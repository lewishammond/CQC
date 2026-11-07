using UnityEngine;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>Opens the store page in the system browser. The fallback when no storefront overlay is available.</summary>
    public sealed class UrlStorePage : IStorePage
    {
        public bool TryOpen(StorePageInfo info)
        {
            if (string.IsNullOrEmpty(info.Url))
                return false;
            Application.OpenURL(info.Url);
            return true;
        }
    }
}
