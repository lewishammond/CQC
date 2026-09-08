# Hello Steam

A minimal end-to-end tour of the Steamworks package: initialize the API, read a few
identity/app values, subscribe to Steam callbacks, and unlock/clear an achievement — all driven
by a single `MonoBehaviour` with an on-screen (IMGUI) panel.

## Running the sample

1. **Import** this sample from the Package Manager (it lands under `Assets/Samples/...`).
2. Add an empty GameObject to a scene and attach the **`HelloSteamSample`** component
   (`Scripts/HelloSteamSample.cs`). No other scene setup is needed — the panel is drawn with
   `OnGUI`.
3. Put a **`steam_appid.txt`** next to the Unity editor executable (for Play mode) or next to the
   built player, containing an app id you own. Steam's public test app **Spacewar** is app id
   **`480`**, and its achievement **`ACH_WIN_ONE_GAME`** (the default in the component) is handy
   for experimenting.
4. Make sure the **Steam client is running and logged in**, then enter Play mode.

## What it shows

- `SteamAPI.InitEx` / `SteamAPI.Shutdown` lifecycle, with the detailed init result and error
  message surfaced in the panel.
- Reading identity/app values: `SteamFriends.GetPersonaName`, `SteamUser.GetSteamID` /
  `BLoggedOn`, `SteamUtils.GetAppID`, `SteamApps.GetCurrentGameLanguage`.
- Typed callbacks via `SteamCallbacks.Subscribe<T>` (`UserStatsReceived_t`,
  `UserAchievementStored_t`). Callbacks are pumped on a background thread and delivered on the
  main thread — the thread that called `Init` — so the handlers can safely touch Unity objects.
- Achievements: `SteamUserStats.SetAchievement` / `ClearAchievement` / `GetAchievement`, followed
  by `StoreStats` to persist.

> Current-user stats load automatically after init on this SDK, so there is no
> `RequestCurrentStats` call — `SetAchievement`/`StoreStats` work once Steam has delivered the
> initial `UserStatsReceived_t`.
