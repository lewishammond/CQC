using System;
using System.Runtime.InteropServices;
using System.Text;

namespace CQC.Game.Utils.SteamBranch
{
    /// <summary>
    /// Reads the Steam branch the local player is opted into ("public" on the default branch).
    /// Uses Steam's flat C API, like Playlists.Steam's SteamNative. Returns null when Steam isn't running.
    /// </summary>
    public static class SteamBranch
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX || UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
        private const string Library = "libsteam_api";
#else
        private const string Library = "steam_api64";
#endif

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SteamAPI_SteamApps_v009();

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SteamAPI_ISteamApps_GetCurrentBetaName(IntPtr self, byte[] name, int nameBufferSize);

        public static string Current
        {
            get
            {
#if !ENABLE_STEAM
                return string.Empty;
#else
                try
                {
                    IntPtr apps = SteamAPI_SteamApps_v009();
                    if (apps == IntPtr.Zero)
                        return null;

                    byte[] buffer = new byte[256];
                    if (!SteamAPI_ISteamApps_GetCurrentBetaName(apps, buffer, buffer.Length))
                        return null;

                    int length = Array.IndexOf(buffer, (byte)0);
                    return Encoding.UTF8.GetString(buffer, 0, length < 0 ? buffer.Length : length);
                }
                catch (DllNotFoundException)
                {
                    return null;
                }
                catch (EntryPointNotFoundException)
                {
                    return null;
                }
#endif
            }
        }
    }
}
