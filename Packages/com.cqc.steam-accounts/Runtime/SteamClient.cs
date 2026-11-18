using Unity.Steamworks.Interop;

namespace CQC.Steam.Accounts
{
    /// <summary>Initializes Steam for the CQC Steam packages.</summary>
    public static class SteamClient
    {
        static bool initialized;

        /// <summary>Initializes Steam and starts callback dispatch. Call once at startup.</summary>
        public static ESteamAPIInitResult Initialize(out string error)
        {
            error = null;
            if (initialized)
                return ESteamAPIInitResult.k_ESteamAPIInitResult_OK;

            var result = SteamAPI.InitEx(out error);
            initialized = result == ESteamAPIInitResult.k_ESteamAPIInitResult_OK;
            return result;
        }

        /// <summary>Stops the Steam client initialized by this helper.</summary>
        public static void Shutdown()
        {
            if (!initialized)
                return;

            SteamAPI.Shutdown();
            initialized = false;
        }
    }
}
