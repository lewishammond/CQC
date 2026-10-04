using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Unity.PlatformToolkit.Steam;
using UnityEngine;

namespace CQC.Game.UI.TextInput.Steam
{
    /// <summary>
    /// Steam's gamepad keyboard overlay. Steam only shows it in Big Picture mode or on Steam Deck; elsewhere
    /// <see cref="IsAvailable"/> is false and the in-game keyboard is used. The dismissal callback arrives through
    /// Platform Toolkit's Steam callback pump, so this is only registered when Steam is initialised.
    /// </summary>
    public sealed class SteamGamepadTextInput : ITextInputProvider
    {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        private const string Library = "steam_api";
#elif UNITY_STANDALONE_LINUX && !UNITY_EDITOR
        private const string Library = "libsteam_api";
#else
        private const string Library = "steam_api64";
#endif
        // k_iSteamUtilsCallbacks (700) + 14.
        private const int GamepadTextInputDismissedCallback = 714;

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SteamAPI_SteamUtils_v010();

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool SteamAPI_ISteamUtils_IsSteamInBigPictureMode(IntPtr self);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool SteamAPI_ISteamUtils_IsSteamRunningOnSteamDeck(IntPtr self);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool SteamAPI_ISteamUtils_ShowGamepadTextInput(IntPtr self, int inputMode, int lineInputMode,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string description, uint charMax,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string existingText);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern uint SteamAPI_ISteamUtils_GetEnteredGamepadTextLength(IntPtr self);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool SteamAPI_ISteamUtils_GetEnteredGamepadTextInput(IntPtr self, byte[] text, uint textLength);

        private static SteamGamepadTextInput s_Instance;
        private TaskCompletionSource<TextInputResult?> m_Pending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterIfSteam()
        {
            if (s_Instance != null || GetUtils() == IntPtr.Zero)
                return;
            s_Instance = new SteamGamepadTextInput();
            SteamCallbacks.OnCallback += s_Instance.OnSteamCallback;
            TextInputService.Register(s_Instance, TextInputService.PlatformPriority);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (s_Instance != null)
                SteamCallbacks.OnCallback -= s_Instance.OnSteamCallback;
            s_Instance = null;
        }

        public bool IsAvailable {
            get {
                var utils = GetUtils();
                return utils != IntPtr.Zero
                    && (SteamAPI_ISteamUtils_IsSteamInBigPictureMode(utils) || SteamAPI_ISteamUtils_IsSteamRunningOnSteamDeck(utils));
            }
        }

        public async Task<TextInputResult?> RequestAsync(TextInputRequest request, CancellationToken cancellationToken)
        {
            var utils = GetUtils();
            if (utils == IntPtr.Zero)
                return null;

            m_Pending = new TaskCompletionSource<TextInputResult?>();
            if (!SteamAPI_ISteamUtils_ShowGamepadTextInput(utils, 0, 0, request.Title, (uint)request.MaxLength, request.InitialText)) {
                m_Pending = null;
                return null;
            }

            using (cancellationToken.Register(() => m_Pending?.TrySetResult(TextInputResult.Cancelled)))
                return await m_Pending.Task;
        }

        private void OnSteamCallback(SteamCallbackMsg msg)
        {
            if (msg.m_iCallback != GamepadTextInputDismissedCallback || m_Pending == null)
                return;

            // GamepadTextInputDismissed_t: bool m_bSubmitted at 0, uint32 m_unSubmittedText at 4.
            bool submitted = msg.m_pubParam != IntPtr.Zero && Marshal.ReadByte(msg.m_pubParam, 0) != 0;
            var pending = m_Pending;
            m_Pending = null;
            pending.TrySetResult(submitted ? new TextInputResult(true, ReadEnteredText()) : TextInputResult.Cancelled);
        }

        private static string ReadEnteredText()
        {
            var utils = GetUtils();
            if (utils == IntPtr.Zero)
                return string.Empty;
            // Length includes the terminating null.
            uint length = SteamAPI_ISteamUtils_GetEnteredGamepadTextLength(utils);
            if (length == 0)
                return string.Empty;
            var buffer = new byte[length];
            if (!SteamAPI_ISteamUtils_GetEnteredGamepadTextInput(utils, buffer, length))
                return string.Empty;
            int end = Array.IndexOf(buffer, (byte)0);
            return Encoding.UTF8.GetString(buffer, 0, end < 0 ? buffer.Length : end);
        }

        private static IntPtr GetUtils()
        {
            try {
                return SteamAPI_SteamUtils_v010();
            } catch (DllNotFoundException) {
                return IntPtr.Zero;
            } catch (EntryPointNotFoundException) {
                return IntPtr.Zero;
            }
        }
    }
}
