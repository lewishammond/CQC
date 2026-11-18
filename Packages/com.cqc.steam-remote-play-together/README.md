# CQC Steam Remote Play Together

An embedded UPM package that turns Unity's low-level `com.unity.steamworks-api` Remote Play calls into one small, lifecycle-safe C# service.

## Setup

The package is embedded at `Packages/com.cqc.steam-remote-play-together` and is referenced by the root manifest. It depends on the project's existing Unity Steamworks API wrapper. Configure the Steamworks package and call `SteamAPI.InitEx` before creating the service.

```csharp
using CQC.Steam.RemotePlayTogether;
using Unity.Steamworks.Interop;

// After SteamAPI.InitEx succeeds:
var remotePlay = new SteamRemotePlayTogether();
remotePlay.SessionConnected += player => Debug.Log($"{player.ClientName} joined");
remotePlay.SessionDisconnected += player => Debug.Log($"{player.ClientName} left");

remotePlay.ShowInviteOverlay();
// Or: remotePlay.Invite(CurrentUser.GetFriends()[0]);
// Or: remotePlay.CreateGuestInvite();
```

Dispose the service before calling `SteamAPI.Shutdown`:

```csharp
remotePlay.Dispose();
SteamAPI.Shutdown();
```

`Sessions` contains only Remote Play Together participants. `Refresh()` reconciles that collection with Steam, while session callbacks keep it current during normal play. The wrapper does not initialize or shut down Steam on your behalf, so it composes cleanly with an existing Steam lifecycle owner.

`EnableDirectInput()` opts into Steam's raw Remote Play mouse/keyboard input path. Consume those input events with Unity's Steamworks API wrapper, then call `DisableDirectInput()` to restore normal merged input.
