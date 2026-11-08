using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CQC.Game.Playlists.Save;
using Unity.PlatformToolkit;
using UnityEngine;
using PT = Unity.PlatformToolkit.PlatformToolkit;

namespace CQC.Game.Playlists.PlatformToolkit
{
    /// <summary>
    /// Saves each playlist as its own Platform Toolkit save ("playlist-&lt;name&gt;") holding one JSON file. Uses the
    /// primary account's saving system (the Steam user) and falls back to local saving where accounts can't save.
    /// </summary>
    public sealed class PlatformToolkitPlaylistStorage : IPlaylistStorage
    {
        public async Task<string> SaveAsync(Playlist playlist, CancellationToken cancellationToken = default)
        {
            if (playlist == null)
                throw new ArgumentNullException(nameof(playlist));
            if (playlist.IsEmpty)
                throw new InvalidOperationException("An empty playlist can't be saved.");

            var savingSystem = await GetSavingSystemAsync();
            cancellationToken.ThrowIfCancellationRequested();

            // Names can only be enumerated while no save is open, so this happens before opening the new one.
            var existing = new HashSet<string>(await savingSystem.EnumerateSaveNames());
            string saveName = PlaylistSerializer.ToSaveName(playlist.Name, existing);
            byte[] bytes = PlaylistSerializer.ToBytes(playlist, DateTime.UtcNow);
            cancellationToken.ThrowIfCancellationRequested();

            // Commit disposes the writable whether or not it succeeds; the using covers failures before it.
            await using var writable = await savingSystem.OpenSaveWritable(saveName);
            await writable.WriteFile(PlaylistSerializer.FileName, bytes);
            await writable.Commit();

            Debug.Log($"[Playlist] Saved '{playlist.Name}' ({playlist.Count} entries) as '{saveName}'.");
            return saveName;
        }

        public async Task<IReadOnlyList<SavedPlaylistInfo>> ListAsync(CancellationToken cancellationToken = default)
        {
            var savingSystem = await GetSavingSystemAsync();
            cancellationToken.ThrowIfCancellationRequested();

            var results = new List<SavedPlaylistInfo>();
            foreach (var saveName in await savingSystem.EnumerateSaveNames()) {
                cancellationToken.ThrowIfCancellationRequested();
                if (!saveName.StartsWith(PlaylistSerializer.SaveNamePrefix, StringComparison.Ordinal))
                    continue;
                byte[] bytes;
                try {
                    bytes = await ReadSaveAsync(savingSystem, saveName);
                } catch (Exception e) when (e is not OperationCanceledException) {
                    Debug.LogWarning($"[Playlist] Couldn't read save '{saveName}': {e.Message}");
                    continue;
                }
                if (PlaylistSerializer.TryReadInfo(bytes, saveName, PlaylistSource.Local, out var info))
                    results.Add(info);
                else
                    Debug.LogWarning($"[Playlist] Save '{saveName}' is unreadable; skipped.");
            }
            results.Sort((a, b) => Nullable.Compare(b.SavedAtUtc, a.SavedAtUtc)); // Newest first.
            return results;
        }

        public async Task<byte[]> ReadAsync(SavedPlaylistInfo info, CancellationToken cancellationToken = default)
        {
            if (info == null)
                throw new ArgumentNullException(nameof(info));
            var savingSystem = await GetSavingSystemAsync();
            cancellationToken.ThrowIfCancellationRequested();
            return await ReadSaveAsync(savingSystem, info.Id);
        }

        public async Task DeleteAsync(SavedPlaylistInfo info, CancellationToken cancellationToken = default)
        {
            if (info == null)
                throw new ArgumentNullException(nameof(info));
            var savingSystem = await GetSavingSystemAsync();
            cancellationToken.ThrowIfCancellationRequested();
            await savingSystem.DeleteSave(info.Id);
            Debug.Log($"[Playlist] Deleted '{info.DisplayName}' ('{info.Id}').");
        }

        private static async Task<byte[]> ReadSaveAsync(ISavingSystem savingSystem, string saveName)
        {
            await using var readable = await savingSystem.OpenSaveReadable(saveName);
            return await readable.ReadFile(PlaylistSerializer.FileName);
        }

        /// <exception cref="NotSupportedException">This platform has neither account nor local saving.</exception>
        private static async Task<ISavingSystem> GetSavingSystemAsync()
        {
            var capabilities = PT.Capabilities;
            if (capabilities.PrimaryAccount && capabilities.AccountSaving) {
                var account = PT.Accounts.Primary.Current ?? await PT.Accounts.Primary.Establish();
                if (account != null)
                    return await account.GetSavingSystem();
            }
            if (capabilities.LocalSaving)
                return PT.LocalSaving;

            throw new NotSupportedException("Saving is not supported on this platform.");
        }
    }
}
