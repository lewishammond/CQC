using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CQC.Game.Playlists.Save;
using Unity.Steam.Interop;
using UnityEngine;
using PtSteamCallbacks = Unity.PlatformToolkit.Steam.SteamCallbacks;

namespace CQC.Game.Playlists.Steam
{
    /// <summary>
    /// Steam Workshop playlists: each item holds the same single JSON file a local save does. Call results go through
    /// Platform Toolkit's Steam callback pump, which owns the Steam client on these builds.
    /// </summary>
    public sealed class SteamPlaylistWorkshop : IPlaylistWorkshop
    {
        private const string Tag = "Playlist";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => PlaylistWorkshop.Register(new SteamPlaylistWorkshop());

        public bool IsAvailable {
            get {
                try {
                    return SteamUser.BLoggedOn(); // Throws when the Steam client isn't initialised.
                } catch (Exception) {
                    return false;
                }
            }
        }

        public async Task<string> PublishAsync(Playlist playlist, CancellationToken cancellationToken = default)
        {
            if (playlist == null)
                throw new ArgumentNullException(nameof(playlist));
            if (playlist.IsEmpty)
                throw new InvalidOperationException("An empty playlist can't be published.");

            var appId = SteamUtils.GetAppID();
            var created = await PtSteamCallbacks.GetCallResult<CreateItemResult_t>(
                () => (ulong)SteamUGC.CreateItem(appId, EWorkshopFileType.k_EWorkshopFileTypeCommunity));
            Check(created.m_eResult, "create the item");
            var fileId = created.m_nPublishedFileId;
            cancellationToken.ThrowIfCancellationRequested();

            // The content is uploaded from a folder holding the one playlist file.
            string folder = Path.Combine(Application.temporaryCachePath, "WorkshopUpload", ((ulong)fileId).ToString());
            Directory.CreateDirectory(folder);
            try {
                File.WriteAllBytes(Path.Combine(folder, PlaylistSerializer.FileName), PlaylistSerializer.ToBytes(playlist, DateTime.UtcNow));

                var update = SteamUGC.StartItemUpdate(appId, fileId);
                SteamUGC.SetItemTitle(update, playlist.Name);
                SteamUGC.SetItemDescription(update, Describe(playlist));
                SteamUGC.SetItemTags(update, new[] { Tag });
                SteamUGC.SetItemVisibility(update, ERemoteStoragePublishedFileVisibility.k_ERemoteStoragePublishedFileVisibilityPublic);
                SteamUGC.SetItemContent(update, folder);
                var submitted = await PtSteamCallbacks.GetCallResult<SubmitItemUpdateResult_t>(
                    () => (ulong)SteamUGC.SubmitItemUpdate(update, null));
                Check(submitted.m_eResult, "upload the item");

                if (created.m_bUserNeedsToAcceptWorkshopLegalAgreement || submitted.m_bUserNeedsToAcceptWorkshopLegalAgreement)
                    SteamFriends.ActivateGameOverlayToWebPage($"steam://url/CommunityFilePage/{(ulong)fileId}");
            } finally {
                try {
                    Directory.Delete(folder, true);
                } catch (IOException) {
                    // Left for the OS to clear with the temp cache.
                }
            }

            Debug.Log($"[Playlist] Published '{playlist.Name}' to the Workshop as {(ulong)fileId}.");
            return ((ulong)fileId).ToString();
        }

        public Task<IReadOnlyList<SavedPlaylistInfo>> ListAsync(CancellationToken cancellationToken = default)
        {
            var results = new List<SavedPlaylistInfo>();
            uint count = SteamUGC.GetNumSubscribedItems();
            var ids = new PublishedFileId_t[count];
            count = SteamUGC.GetSubscribedItems(ids, count);
            for (int i = 0; i < count; i++) {
                cancellationToken.ThrowIfCancellationRequested();
                var id = ids[i];
                string key = ((ulong)id).ToString();
                if (!TryGetFile(id, out string file)) {
                    SteamUGC.DownloadItem(id, true);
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
            var id = ParseId(info);
            var result = await PtSteamCallbacks.GetCallResult<RemoteStorageUnsubscribePublishedFileResult_t>(
                () => (ulong)SteamUGC.UnsubscribeItem(id));
            Check(result.m_eResult, "unsubscribe");
        }

        private static bool TryGetFile(PublishedFileId_t id, out string file)
        {
            file = null;
            var state = (EItemState)SteamUGC.GetItemState(id);
            if ((state & EItemState.k_EItemStateInstalled) == 0)
                return false;
            if (!SteamUGC.GetItemInstallInfo(id, out _, out string folder, 1024, out _) || string.IsNullOrEmpty(folder))
                return false;
            file = Path.Combine(folder, PlaylistSerializer.FileName);
            return File.Exists(file);
        }

        private static PublishedFileId_t ParseId(SavedPlaylistInfo info)
        {
            if (info.Source != PlaylistSource.Workshop || !ulong.TryParse(info.Id, out ulong raw))
                throw new ArgumentException($"'{info.Id}' isn't a Workshop item.", nameof(info));
            return (PublishedFileId_t)raw;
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
