using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CQC.Game.Playlists.Save
{
    /// <summary>Somewhere saved playlists can be listed, read back and removed from (local saves, the Workshop…).</summary>
    public interface IPlaylistLibrary
    {
        /// <summary>Every playlist this library holds. Unreadable saves are left out.</summary>
        Task<IReadOnlyList<SavedPlaylistInfo>> ListAsync(CancellationToken cancellationToken = default);

        /// <summary>The saved bytes, for <see cref="PlaylistSerializer.TryFromBytes"/>.</summary>
        Task<byte[]> ReadAsync(SavedPlaylistInfo info, CancellationToken cancellationToken = default);

        /// <summary>Deletes a local save, or unsubscribes from a Workshop item.</summary>
        Task DeleteAsync(SavedPlaylistInfo info, CancellationToken cancellationToken = default);
    }
}
