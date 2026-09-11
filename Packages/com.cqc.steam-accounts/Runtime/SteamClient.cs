using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Unity.Steam.Interop;

namespace CQC.Steam.Accounts
{
    /// <summary>Initializes Steam for the CQC Steam packages using Valve's flat C API entry point.</summary>
    public static class SteamClient
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        const string NativeLibrary = "steam_api64";
#else
        const string NativeLibrary = "steam_api";
#endif

        static readonly BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static bool initialized;

        /// <summary>Initializes Steam and the Unity Steam wrapper context. Call once at startup.</summary>
        public static ESteamAPIInitResult Initialize(out string error)
        {
            error = null;
            if (initialized)
                return ESteamAPIInitResult.k_ESteamAPIInitResult_OK;

            IntPtr errorBuffer = Marshal.AllocHGlobal(1024);
            try
            {
                Marshal.WriteByte(errorBuffer, 0);
                var result = (ESteamAPIInitResult)SteamAPI_InitFlat(errorBuffer);
                if (result != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                {
                    error = Marshal.PtrToStringUTF8(errorBuffer);
                    return result;
                }

                if (!InitializeUnityContext(out error))
                {
                    SteamAPI.Shutdown();
                    return ESteamAPIInitResult.k_ESteamAPIInitResult_FailedGeneric;
                }

                initialized = true;
                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(errorBuffer);
            }
        }

        /// <summary>Stops the Steam client initialized by this helper.</summary>
        public static void Shutdown()
        {
            if (!initialized)
                return;

            SteamAPI.Shutdown();
            initialized = false;
        }

        static bool InitializeUnityContext(out string error)
        {
            error = null;
            try
            {
                Assembly assembly = typeof(SteamAPI).Assembly;
                Type contextType = assembly.GetType("Unity.Steam.Interop.SteamContext");
                MethodInfo initializeContext = contextType?.GetMethod("Init", StaticMembers);
                MethodInfo startDispatcher = assembly.GetType("Unity.Steam.Interop.SteamCallbackDispatcher")?.GetMethod("Start", StaticMembers);
                if (initializeContext == null || startDispatcher == null || !(bool)initializeContext.Invoke(null, null))
                {
                    error = "Steam initialized, but the Unity Steam client context could not be created.";
                    return false;
                }

                if (!AssignFlatInterfaces(contextType, out error))
                    return false;

                startDispatcher.Invoke(null, new object[] { false });
                return true;
            }
            catch (Exception exception)
            {
                error = exception.InnerException?.Message ?? exception.Message;
                return false;
            }
        }

        static bool AssignFlatInterfaces(Type contextType, out string error)
        {
            error = null;
            var interfaces = new[]
            {
                new { Field = "m_pSteamUser", Pointer = SteamAPI_SteamUser_v023() },
                new { Field = "m_pSteamFriends", Pointer = SteamAPI_SteamFriends_v018() },
                new { Field = "m_pSteamUtils", Pointer = SteamAPI_SteamUtils_v011() },
                new { Field = "m_pSteamRemotePlay", Pointer = SteamAPI_SteamRemotePlay_v004() },
            };

            foreach (var steamInterface in interfaces)
            {
                FieldInfo field = contextType.GetField(steamInterface.Field, StaticMembers);
                if (field == null || steamInterface.Pointer == IntPtr.Zero)
                {
                    error = "Steam did not expose the required " + steamInterface.Field + " interface.";
                    return false;
                }

                field.SetValue(null, steamInterface.Pointer);
            }

            return true;
        }

        [DllImport(NativeLibrary, EntryPoint = "SteamAPI_InitFlat", CallingConvention = CallingConvention.Cdecl)]
        static extern int SteamAPI_InitFlat(IntPtr error);

        [DllImport(NativeLibrary, EntryPoint = "SteamAPI_SteamUser_v023", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr SteamAPI_SteamUser_v023();

        [DllImport(NativeLibrary, EntryPoint = "SteamAPI_SteamFriends_v018", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr SteamAPI_SteamFriends_v018();

        [DllImport(NativeLibrary, EntryPoint = "SteamAPI_SteamUtils_v011", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr SteamAPI_SteamUtils_v011();

        [DllImport(NativeLibrary, EntryPoint = "SteamAPI_SteamRemotePlay_v004", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr SteamAPI_SteamRemotePlay_v004();
    }
}
