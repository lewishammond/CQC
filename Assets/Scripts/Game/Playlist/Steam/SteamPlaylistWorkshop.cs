using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CQC.Game.Playlists.Save;
using Unity.Steamworks.Interop;
using UnityEngine;
using PtSteamCallbacks = Unity.PlatformToolkit.Steam.SteamCallbacks;

namespace CQC.Game.Playlists.Steam
{
    /// <summary>
    /// Steam Workshop playlists: each item holds the same single JSON file a local save does. Steam is reached through
    /// <see cref="SteamNative"/> and call results through Platform Toolkit's callback pump, since Platform Toolkit owns
    /// the Steam client on these builds.
    /// </summary>
    public sealed class SteamPlaylistWorkshop : IPlaylistWorkshop
    {
        private static readonly string[] Tags = { "Playlist" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => PlaylistWorkshop.Register(new SteamPlaylistWorkshop());

        public bool IsAvailable => SteamNative.IsReady;

        public bool OpenBrowser()
        {
            try {
                return SteamNative.OpenOverlay($"steam://url/SteamWorkshopPage/{SteamNative.AppId}");
            } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) {
                return false;
            }
        }

        public async Task<string> PublishAsync(Playlist playlist, CancellationToken cancellationToken = default)
        {
            if (playlist == null)
                throw new ArgumentNullException(nameof(playlist));
            if (playlist.IsEmpty)
                throw new InvalidOperationException("An empty playlist can't be published.");

            uint appId = SteamNative.AppId;
            var created = await PtSteamCallbacks.GetCallResult<CreateItemResult_t>(() => SteamNative.CreateItem(appId));
            Check(created.m_eResult, "create the item");
            ulong fileId = (ulong)created.m_nPublishedFileId;
            cancellationToken.ThrowIfCancellationRequested();

            // The content is uploaded from a folder holding the one playlist file.
            string folder = Path.Combine(Application.temporaryCachePath, "WorkshopUpload", fileId.ToString());
            Directory.CreateDirectory(folder);
            try {
                File.WriteAllBytes(Path.Combine(folder, PlaylistSerializer.FileName), PlaylistSerializer.ToBytes(playlist, DateTime.UtcNow));

                ulong update = SteamNative.StartItemUpdate(appId, fileId);
                SteamNative.SetItemTitle(update, playlist.Name);
                SteamNative.SetItemDescription(update, Describe(playlist));
                SteamNative.SetItemTags(update, Tags);
                SteamNative.SetItemVisibilityPublic(update);
                if (!SteamNative.SetItemContent(update, folder))
                    throw new InvalidOperationException($"Steam rejected the content folder '{folder}'.");
                var submitted = await PtSteamCallbacks.GetCallResult<SubmitItemUpdateResult_t>(() => SteamNative.SubmitItemUpdate(update));
                Check(submitted.m_eResult, "upload the item");

                if (created.m_bUserNeedsToAcceptWorkshopLegalAgreement || submitted.m_bUserNeedsToAcceptWorkshopLegalAgreement)
                    SteamNative.OpenOverlay($"steam://url/CommunityFilePage/{fileId}");
            } finally {
                try {
                    Directory.Delete(folder, true);
                } catch (IOException) {
                    // Left for the OS to clear with the temp cache.
                }
            }

            Debug.Log($"[Playlist] Published '{playlist.Name}' to the Workshop as {fileId}.");
            return fileId.ToString();
        }

        public Task<IReadOnlyList<SavedPlaylistInfo>> ListAsync(CancellationToken cancellationToken = default)
        {
            var results = new List<SavedPlaylistInfo>();
            foreach (ulong id in SteamNative.GetSubscribedItems()) {
                cancellationToken.ThrowIfCancellationRequested();
                string key = id.ToString();
                if (!TryGetFile(id, out string file)) {
                    SteamNative.DownloadItem(id);
                    results.Add(new SavedPlaylistInfo(key, string.Empty, 0, null, PlaylistSource.Workshop, false));
                    continue;
                }
                if (PlaylistSerializer.TryReadInfo(File.ReadAllBytes(file), key, PlaylistSource.Workshop, out var info))
                    results.Add(info);
                else
                    Debug.LogWarning($"[Playlist] Workshop item {key} isn't a readable playlist; skipped.");
            }
            results.Sort((a, b) => Nullable.Compare(b.SavedAtUtc, a.SavedAtUtc));
            return Task.FromResult<IReadOnlyList<SavedPlaylistInfo>>(results);
        }

        public Task<byte[]> ReadAsync(SavedPlaylistInfo info, CancellationToken cancellationToken = default)
        {
            if (info == null)
                throw new ArgumentNullException(nameof(info));
            if (!TryGetFile(ParseId(info), out string file))
                throw new InvalidOperationException($"Workshop item {info.Id} isn't downloaded yet.");
            return Task.FromResult(File.ReadAllBytes(file));
        }

        public async Task DeleteAsync(SavedPlaylistInfo info, CancellationToken cancellationToken = default)
        {
            if (info == null)
                throw new ArgumentNullException(nameof(info));
            ulong id = ParseId(info);
            var result = await PtSteamCallbacks.GetCallResult<RemoteStorageUnsubscribePublishedFileResult_t>(() => SteamNative.UnsubscribeItem(id));
            Check(result.m_eResult, "unsubscribe");
        }

        private static bool TryGetFile(ulong id, out string file)
        {
            file = null;
            if (!SteamNative.IsInstalled(id))
                return false;
            string folder = SteamNative.GetInstallFolder(id);
            if (string.IsNullOrEmpty(folder))
                return false;
            file = Path.Combine(folder, PlaylistSerializer.FileName);
            return File.Exists(file);
        }

        private static ulong ParseId(SavedPlaylistInfo info)
        {
            if (info.Source != PlaylistSource.Workshop || !ulong.TryParse(info.Id, out ulong raw))
                throw new ArgumentException($"'{info.Id}' isn't a Workshop item.", nameof(info));
            return raw;
        }

        // Plain text for the Workshop page; the names are what the file records, so it reads the same for everyone.
        private static string Describe(Playlist playlist)
        {
            var text = new StringBuilder();
            var data = PlaylistSerializer.ToSaveData(playlist, DateTime.UtcNow);
            for (int i = 0; i < data.entries.Count; i++)
                text.Append(i + 1).Append(". ").Append(data.entries[i].modeName).Append(" - ").AppendLine(data.entries[i].mapName);
            return text.ToString();
        }

        private static void Check(EResult result, string what)
        {
            if (result != EResult.k_EResultOK)
                throw new InvalidOperationException($"Steam couldn't {what}: {result}.");
        }
    }
}
