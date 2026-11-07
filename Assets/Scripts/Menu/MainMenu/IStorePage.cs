namespace CQC.Game.Menu.MainMenu
{
    /// <summary>Opens the game's store page so a player can wishlist it. One implementation per storefront.</summary>
    public interface IStorePage
    {
        /// <summary>Opens the page for <paramref name="info"/>. False when this storefront can't open it right now.</summary>
        bool TryOpen(StorePageInfo info);
    }

    /// <summary>Where the game lives on the stores.</summary>
    public readonly struct StorePageInfo
    {
        public readonly uint SteamAppId;
        public readonly string Url;

        public StorePageInfo(uint steamAppId, string url)
        {
            SteamAppId = steamAppId;
            Url = url;
        }
    }
}
