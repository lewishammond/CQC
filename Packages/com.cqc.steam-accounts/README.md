# CQC Steam Accounts

An embedded UPM package for Steam identities, friends, persona names, and profile pictures. It depends on Unity's `com.unity.steamworks-api` package and expects your application to initialize Steam before use.

```csharp
using CQC.Steam.Accounts;
using CQC.Steam.RemotePlayTogether;
using UnityEngine;

SteamAccountId[] friends = CurrentUser.GetFriends();
Debug.Log(CurrentUser.GetName(friends[0]));

if (CurrentUser.TryGetProfilePicture(friends[0], SteamProfilePictureSize.Large, out Texture2D avatar))
    avatarImage.texture = avatar; // Destroy the texture when your UI no longer needs it.

remotePlayTogether.Invite(friends[0]);
```

Steam returns `-1` while an avatar is loading and `0` when none is available. In both cases `TryGetProfilePicture` returns `false`; call it again later. `GetProfilePictureHandle` is available when a lower-level image handle is preferable.
