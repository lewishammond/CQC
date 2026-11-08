using System.Threading;
using System.Threading.Tasks;

namespace CQC.Game.Playlists.Save
{
    /// <summary>
    /// Shares playlists with other players (the Steam Workshop on Steam builds). Listing returns subscribed items;
    /// deleting unsubscribes. Registered by the platform assembly through <see cref="PlaylistWorkshop.Register"/>.
    /// </summary>
    public interface IPlaylistWorkshop : IPlaylistLibrary
    {
        /// <summary>False when the platform client isn't running.</summary>
        bool IsAvailable { get; }

        /// <summary>Publishes <paramref name="playlist"/> as a new item. Returns its ID.</summary>
        Task<string> PublishAsync(Playlist playlist, CancellationToken cancellationToken = default);

        /// <summary>Opens the platform's Workshop page for this game (e.g. in the Steam overlay). False when it can't.</summary>
        bool OpenBrowser();
    }
}
