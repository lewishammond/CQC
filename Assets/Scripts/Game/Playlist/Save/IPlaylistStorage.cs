using System.Threading;
using System.Threading.Tasks;

namespace CQC.Game.Playlists.Save
{
    /// <summary>Where playlists are saved. The Platform Toolkit implementation saves under the primary account.</summary>
    public interface IPlaylistStorage : IPlaylistLibrary
    {
        /// <summary>Writes <paramref name="playlist"/> as a new save named after <see cref="Playlist.Name"/>. Returns the save name.</summary>
        Task<string> SaveAsync(Playlist playlist, CancellationToken cancellationToken = default);
    }
}
