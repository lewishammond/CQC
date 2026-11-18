using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Unity.Steamworks.Interop;

namespace CQC.Game.Playlists.Steam
{
    /// <summary>
    /// Steam's flat C API, called directly. Platform Toolkit starts Steam through its own bridge, so the Steamworks
    /// interop wrappers (which need their own SteamAPI.Init) throw; the flat functions work on the client Platform
    /// Toolkit started. Accessor versions must match Assets/Plugins/Steamworks/steam_api64.dll.
    /// Only the interop's plain data types (result structs, enums, IDs) are used from the wrapper package.
    /// </summary>
    internal static class SteamNative
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        private const string Library = "libsteam_api";
#elif UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
        private const string Library = "libsteam_api";
#else
        private const string Library = "steam_api64";
#endif

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SteamAPI_SteamUGC_v021();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SteamAPI_SteamUser_v023();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SteamAPI_SteamUtils_v011();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SteamAPI_SteamFriends_v018();

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SteamAPI_ISteamUser_BLoggedOn(IntPtr self);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern uint SteamAPI_ISteamUtils_GetAppID(IntPtr self);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SteamAPI_ISteamUtils_IsOverlayEnabled(IntPtr self);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void SteamAPI_ISteamFriends_ActivateGameOverlayToWebPage(IntPtr self, byte[] url, int mode);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern ulong SteamAPI_ISteamUGC_CreateItem(IntPtr self, uint appId, int fileType);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern ulong SteamAPI_ISteamUGC_StartItemUpdate(IntPtr self, uint appId, ulong fileId);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SteamAPI_ISteamUGC_SetItemTitle(IntPtr self, ulong handle, byte[] title);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SteamAPI_ISteamUGC_SetItemDescription(IntPtr self, ulong handle, byte[] description);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SteamAPI_ISteamUGC_SetItemVisibility(IntPtr self, ulong handle, int visibility);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SteamAPI_ISteamUGC_SetItemTags(IntPtr self, ulong handle, ref StringArray tags,
            [MarshalAs(UnmanagedType.U1)] bool allowAdminTags);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SteamAPI_ISteamUGC_SetItemContent(IntPtr self, ulong handle, byte[] folder);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern ulong SteamAPI_ISteamUGC_SubmitItemUpdate(IntPtr self, ulong handle, byte[] changeNote);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern uint SteamAPI_ISteamUGC_GetNumSubscribedItems(IntPtr self, [MarshalAs(UnmanagedType.U1)] bool includeLocallyDisabled);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern uint SteamAPI_ISteamUGC_GetSubscribedItems(IntPtr self, [In, Out] ulong[] ids, uint max,
            [MarshalAs(UnmanagedType.U1)] bool includeLocallyDisabled);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern uint SteamAPI_ISteamUGC_GetItemState(IntPtr self, ulong fileId);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SteamAPI_ISteamUGC_GetItemInstallInfo(IntPtr self, ulong fileId, out ulong sizeOnDisk,
            IntPtr folder, uint folderSize, out uint timeStamp);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SteamAPI_ISteamUGC_DownloadItem(IntPtr self, ulong fileId, [MarshalAs(UnmanagedType.U1)] bool highPriority);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern ulong SteamAPI_ISteamUGC_UnsubscribeItem(IntPtr self, ulong fileId);

        [StructLayout(LayoutKind.Sequential)]
        private struct StringArray
        {
            public IntPtr Strings;
            public int Count;
        }

        /// <summary>True when the Steam client is running, initialised and logged on.</summary>
        public static bool IsReady {
            get {
                try {
                    var user = SteamAPI_SteamUser_v023();
                    return user != IntPtr.Zero && SteamAPI_SteamUGC_v021() != IntPtr.Zero && SteamAPI_ISteamUser_BLoggedOn(user);
                } catch (DllNotFoundException) {
                    return false;
                } catch (EntryPointNotFoundException) {
                    return false;
                }
            }
        }

        public static uint AppId => SteamAPI_ISteamUtils_GetAppID(SteamAPI_SteamUtils_v011());

        /// <summary>
        /// Opens a steam:// <paramref name="url"/> in the overlay, or in the Steam client when the overlay can't hook
        /// this process (the Editor, or before the overlay attaches).
        /// </summary>
        public static bool OpenOverlay(string url)
        {
            if (SteamAPI_ISteamUtils_IsOverlayEnabled(SteamAPI_SteamUtils_v011()))
                SteamAPI_ISteamFriends_ActivateGameOverlayToWebPage(SteamAPI_SteamFriends_v018(), Utf8(url), 0);
            else
                UnityEngine.Application.OpenURL(url);
            return true;
        }

        private static IntPtr Ugc => SteamAPI_SteamUGC_v021();

        public static ulong CreateItem(uint appId) => SteamAPI_ISteamUGC_CreateItem(Ugc, appId, (int)EWorkshopFileType.k_EWorkshopFileTypeCommunity);

        public static ulong StartItemUpdate(uint appId, ulong fileId) => SteamAPI_ISteamUGC_StartItemUpdate(Ugc, appId, fileId);

        public static void SetItemTitle(ulong handle, string title) => SteamAPI_ISteamUGC_SetItemTitle(Ugc, handle, Utf8(title));

        public static void SetItemDescription(ulong handle, string description) => SteamAPI_ISteamUGC_SetItemDescription(Ugc, handle, Utf8(description));

        public static void SetItemVisibilityPublic(ulong handle) => SteamAPI_ISteamUGC_SetItemVisibility(Ugc, handle,
            (int)ERemoteStoragePublishedFileVisibility.k_ERemoteStoragePublishedFileVisibilityPublic);

        public static bool SetItemContent(ulong handle, string folder) => SteamAPI_ISteamUGC_SetItemContent(Ugc, handle, Utf8(folder));

        public static ulong SubmitItemUpdate(ulong handle) => SteamAPI_ISteamUGC_SubmitItemUpdate(Ugc, handle, null);

        public static void SetItemTags(ulong handle, IReadOnlyList<string> tags)
        {
            var pointers = new IntPtr[tags.Count];
            var array = Marshal.AllocHGlobal(IntPtr.Size * Math.Max(1, tags.Count));
            try {
                for (int i = 0; i < tags.Count; i++) {
                    var bytes = Utf8(tags[i]);
                    pointers[i] = Marshal.AllocHGlobal(bytes.Length);
                    Marshal.Copy(bytes, 0, pointers[i], bytes.Length);
                }
                Marshal.Copy(pointers, 0, array, pointers.Length);
                var strings = new StringArray { Strings = array, Count = tags.Count };
                SteamAPI_ISteamUGC_SetItemTags(Ugc, handle, ref strings, false);
            } finally {
                foreach (var pointer in pointers) {
                    if (pointer != IntPtr.Zero)
                        Marshal.FreeHGlobal(pointer);
                }
                Marshal.FreeHGlobal(array);
            }
        }

        public static ulong[] GetSubscribedItems()
        {
            uint count = SteamAPI_ISteamUGC_GetNumSubscribedItems(Ugc, false);
            var ids = new ulong[count];
            if (count == 0)
                return ids;
            uint filled = SteamAPI_ISteamUGC_GetSubscribedItems(Ugc, ids, count, false);
            if (filled < count)
                Array.Resize(ref ids, (int)filled);
            return ids;
        }

        public static bool IsInstalled(ulong fileId)
            => ((EItemState)SteamAPI_ISteamUGC_GetItemState(Ugc, fileId) & EItemState.k_EItemStateInstalled) != 0;

        public static string GetInstallFolder(ulong fileId)
        {
            const int size = 1024;
            var buffer = Marshal.AllocHGlobal(size);
            try {
                if (!SteamAPI_ISteamUGC_GetItemInstallInfo(Ugc, fileId, out _, buffer, size, out _))
                    return null;
                var bytes = new byte[size];
                Marshal.Copy(buffer, bytes, 0, size);
                int end = Array.IndexOf(bytes, (byte)0);
                return Encoding.UTF8.GetString(bytes, 0, end < 0 ? size : end);
            } finally {
                Marshal.FreeHGlobal(buffer);
            }
        }

        public static void DownloadItem(ulong fileId) => SteamAPI_ISteamUGC_DownloadItem(Ugc, fileId, true);

        public static ulong UnsubscribeItem(ulong fileId) => SteamAPI_ISteamUGC_UnsubscribeItem(Ugc, fileId);

        private static byte[] Utf8(string text)
        {
            if (text == null)
                return null;
            var bytes = new byte[Encoding.UTF8.GetByteCount(text) + 1];
            Encoding.UTF8.GetBytes(text, 0, text.Length, bytes, 0);
            return bytes;
        }
    }
}
