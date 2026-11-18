using UnityEngine;
using Unity.Steamworks.Interop;

namespace Unity.Steamworks.Samples
{
    /// <summary>
    /// A minimal end-to-end tour of the Steamworks package: initialize the API, read a few
    /// identity/app values, subscribe to Steam callbacks, and unlock/clear an achievement.
    ///
    /// To run it, with the Steam client running and logged in, Steam needs a
    /// <c>steam_appid.txt</c> holding an app id you own. In the editor that file goes in the
    /// PROJECT ROOT (the folder containing <c>Assets</c>), which is the editor's working
    /// directory — Project Settings &gt; Steamworks will write it for you. In a built player it
    /// goes next to the executable, which the package's build step writes from the same setting.
    /// The default achievement id below (<c>ACH_WIN_ONE_GAME</c>) belongs to Steam's public test
    /// app "Spacewar" (app id 480), so <c>480</c> is a convenient value for experimenting.
    ///
    /// Callbacks are pumped for you on a background thread once <see cref="SteamAPI.Init"/>
    /// succeeds and are delivered here on the main thread (the thread that called Init), so it is
    /// safe to touch Unity objects from the handlers below.
    /// </summary>
    public sealed class HelloSteamSample : MonoBehaviour
    {
        [Tooltip("Achievement API name to unlock/clear. ACH_WIN_ONE_GAME exists on Spacewar (app 480).")]
        public string achievementId = "ACH_WIN_ONE_GAME";

        bool m_Initialized;
        string m_InitError;
        string m_PersonaName = "-";
        string m_SteamId = "-";
        string m_AppId = "-";
        string m_Language = "-";
        string m_LastCallback = "(none yet)";

        void OnEnable()
        {
            var result = SteamAPI.InitEx(out m_InitError);
            m_Initialized = result == ESteamAPIInitResult.k_ESteamAPIInitResult_OK;
            if (!m_Initialized)
            {
                Debug.LogError($"[HelloSteam] SteamAPI.InitEx failed: {result} — {m_InitError}");
                return;
            }

            // Typed subscriptions: the handler receives the decoded callback struct.
            SteamCallbacks.Subscribe<UserStatsReceived_t>(OnUserStatsReceived);
            SteamCallbacks.Subscribe<UserAchievementStored_t>(OnAchievementStored);

            m_PersonaName = SteamFriends.GetPersonaName();
            m_SteamId = SteamUser.GetSteamID().ConvertToUint64().ToString();
            m_AppId = SteamUtils.GetAppID().ToString();
            m_Language = SteamApps.GetCurrentGameLanguage();
            Debug.Log($"[HelloSteam] Initialized as {m_PersonaName} (SteamID {m_SteamId}), app {m_AppId}.");
        }

        void OnDisable()
        {
            if (!m_Initialized)
                return;

            SteamCallbacks.Unsubscribe<UserStatsReceived_t>(OnUserStatsReceived);
            SteamCallbacks.Unsubscribe<UserAchievementStored_t>(OnAchievementStored);
            SteamAPI.Shutdown();
            m_Initialized = false;
        }

        void OnUserStatsReceived(UserStatsReceived_t data)
        {
            m_LastCallback = $"UserStatsReceived (result {data.m_eResult})";
            Debug.Log($"[HelloSteam] Stats received for {data.m_steamIDUser.ConvertToUint64()}: {data.m_eResult}");
        }

        void OnAchievementStored(UserAchievementStored_t data)
        {
            m_LastCallback = "UserAchievementStored";
            Debug.Log("[HelloSteam] Achievement store confirmed by Steam.");
        }

        void OnGUI()
        {
            const int width = 460;
            GUILayout.BeginArea(new Rect(12, 12, width, 320), GUI.skin.box);

            GUILayout.Label("<b>Hello Steam</b>");
            if (!m_Initialized)
            {
                GUILayout.Label("Steam is not initialized.");
                GUILayout.Label(string.IsNullOrEmpty(m_InitError) ? "Is the Steam client running?" : m_InitError);
                GUILayout.EndArea();
                return;
            }

            GUILayout.Label($"Persona:  {m_PersonaName}");
            GUILayout.Label($"SteamID:  {m_SteamId}");
            GUILayout.Label($"App ID:   {m_AppId}");
            GUILayout.Label($"Language: {m_Language}");
            GUILayout.Label($"Logged on: {SteamUser.BLoggedOn()}");
            GUILayout.Space(8);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Achievement:", GUILayout.Width(90));
            achievementId = GUILayout.TextField(achievementId);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Unlock"))
            {
                SteamUserStats.SetAchievement(achievementId);
                SteamUserStats.StoreStats(); // Store persists it and raises UserAchievementStored_t.
            }
            if (GUILayout.Button("Clear"))
            {
                SteamUserStats.ClearAchievement(achievementId);
                SteamUserStats.StoreStats();
            }
            if (GUILayout.Button("Check"))
            {
                SteamUserStats.GetAchievement(achievementId, out bool achieved);
                m_LastCallback = $"{achievementId} achieved = {achieved}";
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label($"Last event: {m_LastCallback}");

            GUILayout.EndArea();
        }
    }
}
