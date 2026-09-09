# Remote Play Together Lobby sample

Import this sample from **Package Manager → CQC Steam Remote Play Together → Samples**, then add `SteamRemotePlayLobbySample` to an empty GameObject in a scene.

It creates a uGUI lobby at runtime with one host and seven guest slots (eight players total). The UI supplies Steam overlay and guest-invite actions, displays connected Remote Play Together players, loads their available profile pictures, and raises `StartRequested` when the host selects **Start Game**.

The sample initializes and shuts down Steam so it works standalone. In production, replace that local lifecycle with your application's Steam lifecycle and use `SteamRemotePlayTogether` directly.
