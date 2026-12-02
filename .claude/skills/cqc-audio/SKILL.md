---
name: cqc-audio
description: Read BEFORE adding, changing or explaining any CQC sound — sound cues, audio hooks (EngineAudio, ShipAudio, WeaponAudio, …Audio components), the voice pool / Sound.Player, the GameMixer, split-screen audio, music, UI sounds, or the Sound Monitor. Covers where sound code goes, the gameplay/audio separation rule and how to wire a new sound.
---

# CQC audio

The user-facing guide is `Assets/Audio/README.md` — read it first; keep it updated when
the system changes (it's the user's documentation).

## Rules
- **Gameplay never references audio.** No AudioSource/AudioClip/Sound.Player in gameplay or UI
  code. Gameplay may only gain plain C# events or read-only getters (`Engine.DisplayedThrottle`,
  `Weapon.Fired`, `ProjectileEvents.Hit`). Hooks in `Assets/Scripts/Game/Audio/Hooks/`
  (asmdef `CQC.Game.Audio.Hooks`) subscribe and play cues. Dependency: Hooks → gameplay, never back.
- Every sound goes through a `SoundCue` asset (`Assets/Audio/Cues/<Feature>/<Action>.asset`,
  named after the action, **Notes** field says which hook slot plays it) and `Sound.Player`.
- Always pass the hook as `source` (`Sound.Player.Play(cue, pos, this)`) so the Sound Monitor attributes it.
- Loops: `StartLoop` → `SetInput(0..1)` each frame → `Stop()` (also in `OnDisable`). Don't keep a
  loop running while silent; stop it (see `EngineAudio` silentBelow).
- **Loading is Addressables, all at boot, resident.** `SoundCue.clipReferences` are `AssetReferenceT<AudioResource>`
  (never hard clip refs). `SoundLibrary` discovers every Addressable SoundCue by type (no labels/lists) and loads its
  clips plus audio data. `GlobalAudio` waits for it, and matches wait via `SoundLoadGate` (`IMustLoadBeforePlay`).
  `SoundAddressablesSync` (Editor postprocessor) makes new or changed cues and their clips Addressable (`Audio` group).
  Don't add per-hook loading. A cue played before load drops as `DropReason.NotLoaded`. In tests, use
  `cue.SetLoadedClipsForTests(...)`.
- Every cue sets a GameMixer group. Positional by default (split-screen panned via
  `SplitScreenAudioEmitter`); `heardEverywhere` for UI/music/announcer.
- Pausing (pause menu, controller disconnect) sets `AudioListener.pause`. A cue with `playsWhilePaused`
  (`AudioSource.ignoreListenerPause`) still plays; only the menu cues (`Cues/UI/Menu*`) have it ticked.
- No per-frame allocations in hooks; unsubscribe in `OnDisable`.
- Feel/loudness tuning: change cue assets, then ask the user to playtest.

## Where hooks go
- Per-object sounds: a `…Audio` component on that prefab (ship, bullet via `ProjectileSounds`, explosion via
  `ExplosionAudio`, flag, buoy, props). Each prefab picks its own cues — that is how ships/bullets/explosions differ.
- King of the Hill: `Hooks/World/HillAudio` on `Prefabs/Props/Hill/HillZone.prefab` listens to the plain C# event
  `HillZone.StatusChanged` (Activated, Live, Captured, Contested, Neutral → Lost, Moving) and loops `HillHoldLoop`
  while held. Cues `Assets/Audio/Cues/Hill/` are placeholders reusing Flag clips (Addressable `Audio` group, `SoundCue` label).
- Always-on / runtime-created things (match, menus, intro/results, ambience): components on
  `Assets/Audio/GlobalAudio.prefab` (Addressable `GlobalAudio`, loaded by `AudioBootstrap`). Use `ObjectWatcher<T>`
  for objects that appear at runtime. Don't add AudioSources to gameplay/UI prefabs.
- Bullet hits: `ProjectileHit.Surface` (`ImpactSurface.Hull/Shield/Solid`, from `ImpactReceiver.Surface`) picks the cue in
  `WeaponAudio`/`ProjectileSounds` (Hit Damageable / Hit Shield / Hit Other); `hitConfirm` follows the shooter's ship.
- Clips come from the library outside the repo (`G:/Asset Dump/SciFiSounds`). Copy only used clips into
  `Assets/Audio/SoundPack/<Folder>/` and un-ignore each `.wav`, its `.meta` and the folder `.meta` in `.gitignore`:
  the `.meta` GUIDs are what cues reference, so they must be committed.
- Presentation code exposes beats as plain events (`MatchIntroSequence.Beat`, `ShipDeathFx.Bursting`) — never clips.

## Editor driving
Create cues / wire prefabs with `unity command eval_file` + SerializedObject (see the git history
of `Assets/Audio/Cues`). Mixer internals are only reachable by reflection on
`UnityEditor.Audio.AudioMixerController` — exposed-parameter arrays are kept sorted by name.
