# CQC Sound — how it works and how to change it

Three ideas:

1. **A Sound Cue is one kind of sound** ("ship engine", "bullet hits rock", "menu move").
   It's an asset in `Assets/Audio/Cues/<Feature>/`. It holds the clips and how they play.
2. **A hook decides *when* a cue plays.** Hooks are components named `<Thing>Audio`
   (`EngineAudio`, `ShipAudio`, `WeaponAudio`...) sitting on prefabs. They listen to
   gameplay events. Gameplay code never plays sounds itself.
3. **The Sound Monitor shows what's playing** and who played it.

```
gameplay event ──► hook component (…Audio) ──► Sound Cue asset ──► mixer group
 (Engine throttle,    on the prefab,            clips, loudness,     GameMixer:
  ShipHealth.Damaged)  has a cue slot per event   pitch, distance      SFX/Ship, UI…
```

---

## I want to change how something sounds

1. **Find the cue.**
   - Easiest: enter Play Mode, open **CQC → Windows → Sound Monitor**, make the sound
     happen, click the cue name in the list. It's selected in the Project window.
   - Or search the Project window: cues are named after the action
     (`ShipEngineMain`, `BulletHitRock`, `ShipDeath`…) under `Assets/Audio/Cues/`.
2. **Edit the cue** in the Inspector:
   - **Clips** — drag in different clips. Several clips = a random one each play.
   - **Loudness / Pitch** and their **Variety** — variety stops repeats sounding robotic.
   - **Full Loudness Distance / Silent Distance** — how far away it can be heard.
   - **Fade With Distance** — loudness across that range. The default drops quickly close up and tails
     off, like a real sound (about half as loud a quarter of the way out). A straight line makes everything
     on screen sound equally close.
   - **Muffle With Distance** — how much duller it gets far away (0 = just as bright far away).
   - Sounds pan by where they are on your screen (the edge of your screen = that side), never fully into one ear.
   - **Max At Once / Min Gap** — stops rapid sounds (gunfire) from piling up.
   - **Max Length / Fade Out Time** — cuts a long clip short with a fade (0 = whole clip). Used on ShipDeathBurst.
   - **Plays While Paused** — keeps playing while the game is paused (pause menu, controller disconnect).
     Only the menu sounds (`Cues/UI/Menu*`) have it ticked; game sounds stay silent while paused.
   - **Importance** — when the game runs out of voices, low importance gets cut first.
   - Loops only: **Loudness By Input / Pitch By Input** curves (input is e.g. throttle 0–1)
     and **Responsiveness** (how fast it follows the input).
3. **Preview** with the buttons at the bottom of the cue Inspector. For loops, drag the
   **Loop input** slider to hear it at different throttle.

Changes apply immediately, even in Play Mode.

## I want to find where a sound comes from

- **Sound Monitor** (Play Mode): every row shows the **cue**, the **clip**, and the
  **object · hook** that played it. Click the object to select it in the Hierarchy.
  **Mute** / **Solo** a cue to work out which one you're hearing.
  "Recent plays" also lists dropped sounds and *why* (no clips, not loaded yet, too soon, out of voices).
- **Cue Inspector → "Find everything that uses this cue"** lists every prefab/scene using it.
- Each cue has a **Notes** field saying what triggers it and which hook slot it's in.

## I want to add a new clip

1. Drop audio files anywhere under `Assets/Audio/` (the sound pack lives in `Assets/Audio/SoundPack/`).
2. Either drag them into an existing cue's **Clips**, or select them, right-click →
   **Create → CQC → Audio → Sound Cue From Clips** to make a new cue (move it into the
   right `Assets/Audio/Cues/<Feature>/` folder and name it after the action).
3. Set the cue's **Mixer Group** (see below), then drag the cue into a hook's slot.

## Loading (Addressables)

You never set up loading. Every cue and every clip a cue uses is **Addressable**, and the game loads them all once
at startup, then keeps them loaded:

- Creating or changing a cue makes it Addressable automatically, along with its clips. New entries go in the
  **Audio** group. Anything already in another group stays there.
- At startup `SoundLibrary` finds every Addressable Sound Cue (any group, no label needed). It loads the clips and
  waits until their audio data is ready.
- The always-on hooks (`GlobalAudio`) only appear once loading is done, and a match won't start until it is.
- A cue that plays before it's loaded is dropped and shows **"dropped: not loaded yet"** in the Sound Monitor. A cue
  that is *never* loaded (not Addressable) also logs a warning naming it.
- The test `SoundAddressablesTests` fails if any cue or clip isn't Addressable.

## I want a sound on an event that already has a hook slot

Open the prefab, find the `…Audio` component, drag your cue into the empty slot.
Empty slots are silent. Current hooks:

| Hook | Lives on | Slots |
|---|---|---|
| `EngineAudio` | each `Engine` on a ship | Loop (follows throttle), Ignite, Cut Off, Silent Below |
| `ShipAudio` | ship root | Hull Hit (+Critical), Shield Hit / Broken / Back Online, Collision light + Collision Hard (scaled by speed; Hard Bump Threshold picks which), Low Health Loop, Out Of Bounds Left / Tick / Final Tick / Returned, Death, Death Burst, Respawn Warning / Arrive, Dash (from `ShipMovement.Dashed`) |
| `WeaponAudio` | ship root | Shot, Empty, Recharged, Hit Damageable, Hit Shield, Hit Other, Fizzle, Hit Confirm (plays on the shooter's own ship when their shot lands on a ship's hull or shield) |
| `PowerUpAudio` | ship root | Default Started / Refreshed / Ended, plus a row per power-up effect (own cues + a loop while active) |
| `ProjectileSounds` | **bullet prefab** | Hit Damageable, Hit Shield, Hit Other, Fizzle — overrides the firing weapon's cue for this bullet only |
| `ExplosionAudio` | **explosion prefab** (`ShipExplosion`, `BulletExplosion`, new ones) | Blast, played each time the pooled explosion spawns |
| `PowerUpSpawnerAudio` | power-up buoy prefab | Ready, Collected |
| `FlagAudio` | `Flag` prefab | Picked Up, Dropped, Returned, Captured, Respawned, Carried Loop |
| `HillAudio` | `HillZone` prefab (King of the Hill) | Activated, Live, Captured, Contested, Lost, Moving, Hold Loop (placeholder flag clips in `Cues/Hill`) |
| `DestructionAudio` | props with pixel destruction (rocks, cargo...) | Chip (throttle with Min Gap), Severed |
| `BreakableAudio` | props that shatter | Broken |
| `MatchTimeAudio`, `ControlAudio` | `GlobalAudio.prefab` | final-seconds clock ticks (+ last ticks); value steppers, callsign cursor and letter roll; join-menu ship change (click + whoosh) |
| `PlayerJoinAudio` | `GlobalAudio.prefab` | join menu only: player joined, readied up, un-readied (leave Unready empty for silence) |
| `VolumeSliderBinding` | any uGUI Slider (0-1) | not a sound: makes the slider a saved volume slider for a channel |
| `MatchAudio`, `MatchIntroAudio`, `MatchResultsAudio`, `MenuAudio`, `AmbienceAudio` | **`Assets/Audio/GlobalAudio.prefab`** | match end, flag scored; intro card (also the match-start sting; per-mode override on the GameModeDescription, plus its announcer line, fades out over the countdown, silent by GO) / tags / 3-2-1 / GO; results beats; menu move / confirm / back; space ambience bed |

### Different ships, bullets and explosions sound different

Hooks live on prefabs, so every prefab picks its own cues:
- **Ship engines / ship sounds** — put `EngineAudio` / `ShipAudio` on the new ship prefab and choose its cues (copy
  the component values from `Ship-Aries`).
- **Bullets** — add `ProjectileSounds` to the bullet prefab; its cues replace the weapon's for that bullet.
- **Explosions** — add `ExplosionAudio` to the explosion prefab and set its Blast cue.
- **Power-ups** — add a row for the effect in the ship's `PowerUpAudio`.

### The always-on hooks (`GlobalAudio.prefab`)

Menus, the match, the intro/results screens and the ambience are not on any scene. They live on
`Assets/Audio/GlobalAudio.prefab`, which is an Addressable (address `GlobalAudio`). `AudioBootstrap` loads it
once at startup and keeps it across scenes. Open the prefab to change cues, or add a hook component to it.
Add a second `AmbienceAudio` for more ambience layers. If the prefab isn't there the game just has no global sounds.

## I want a sound on a brand-new event (adding a hook)

Gameplay events that exist for sound/VFX listeners: `Weapon.Fired/DryFired/Recharged`, `ProjectileEvents.Hit/Expired`,
`ShipDeathFx.Bursting`, `DestructionObject.Chipped/Severed`, `MatchIntroSequence.Beat`, `MatchResultsScreen.Beat`.
Things created at runtime (match runner, intro, results) are found by a global hook with `ObjectWatcher<T>`.

Rule: **gameplay code must not know sound exists.** It may only gain a plain C# event or a
read-only property. All sound code lives in `Assets/Scripts/Game/Audio/Hooks/`.

1. **Make sure gameplay exposes the moment.** Look for an existing `event` on the component
   (e.g. `ShipHealth.Damaged`, `PowerUpSpawner.Collected`). If there isn't one, add a plain
   event to the gameplay class, e.g.

   ```csharp
   public event Action Docked;          // in the gameplay class
   ...
   Docked?.Invoke();                    // where it happens
   ```

2. **Write (or extend) a hook** in `Assets/Scripts/Game/Audio/Hooks/<Feature>/<Thing>Audio.cs`:

   ```csharp
   using CQC.Game.Stations;              // the gameplay assembly (add it to the Hooks asmdef)
   using UnityEngine;

   namespace CQC.Game.Audio.Hooks
   {
       public sealed class DockAudio : MonoBehaviour
       {
           [Tooltip("Ship docks at a station.")]
           [SerializeField] private SoundCue docked;

           private Station m_Station;

           private void Awake() => m_Station = GetComponent<Station>();
           private void OnEnable() => m_Station.Docked += OnDocked;
           private void OnDisable() => m_Station.Docked -= OnDocked;

           // Always pass `this` so the Sound Monitor can show who played it.
           private void OnDocked() => Sound.Player.Play(docked, transform, this);
       }
   }
   ```

3. If the hook needs a new gameplay assembly, add it to
   `Assets/Scripts/Game/Audio/Hooks/CQC.Game.Audio.Hooks.asmdef` → references.
   (Never the other way round: gameplay asmdefs never reference audio.)
4. Add the hook component to the prefab, create the cue, drag it in.

### The three ways to play

```csharp
Sound.Player.Play(cue, position, this);          // one-shot at a point (bullet hit)
Sound.Player.Play(cue, transform, this);         // one-shot that follows a moving thing
var loop = Sound.Player.StartLoop(cue, transform, this);  // a loop you drive:
loop.SetInput(throttle01);                        //   every frame, 0–1
loop.Stop(fadeSeconds);                           //   when done (also stop in OnDisable)
```

Optional extra arguments on `Play`: loudness scale and pitch scale (e.g. louder for a
harder hit — see `ShipAudio.OnImpacted`).

## Clips and Random Audio Containers

A cue's **Clips** list takes both plain Audio Clips and Unity **Audio Random Container** assets (anything that is an
`AudioResource`), mixed freely. With several entries the cue picks one at random; a Random Audio Container then does
its own picking/volume/pitch variation inside, on top of the cue's Loudness/Pitch Variety. Handy for gunshots: make one
container, put it in a single-entry cue. "Create Sound Cue From Clips" accepts either kind.

## Player volume settings

`AudioVolumes.Set(VolumeChannel.Sfx, 0.5f)` / `.Save()` change and store the five volumes (saved in `GameSettings`,
applied to the mixer). To make a settings screen: add a uGUI Slider (0-1) and a `VolumeSliderBinding`; pick the channel.

## Loudness targets

"Level" = how loud the clip is at its loudest moment + the cue's Loudness + the mixer group's volume.
Everything is set relative to the gunshot (`WeaponShot`, about −36 dB). Pick a new cue's Loudness to land in its band:

| Sound | vs gunshot |
|---|---|
| Ship death, big match stingers, announcer | +10 to +20 |
| Objective events (flag captured/returned, hill) | +6 to +14 (captured loudest) |
| Menu confirm, match timer last tick | +5 to +8 |
| Menu move/back, timer tick, power-up ready | +2 to +6 |
| Gunshot, hits, own-ship feedback (shield, low health, respawn) | −4 to +1 |
| Engine, out-of-bounds ticks, debris chips, callsign typing | −8 to −4 |
| Ambience | about −10 |

The `Ship` group sits at −12 dB. If a cue at Loudness 1.0 is still too quiet, the clip needs normalising or replacing.

## Mixer (`Assets/Audio/Mixers/GameMixer.mixer`)

Pick a group on every cue:

| Group | Use for |
|---|---|
| SFX/Ship | engines, shields, ship systems |
| SFX/Weapons | shots |
| SFX/Impacts | hits, bumps |
| SFX/World | explosions, props |
| SFX/World/Ambience | ambience beds (own player slider; keeps World's ducking and reverb) |
| UI | menus, HUD |
| Music | music |
| Announcer | voice lines |

Every SFX group (Ship included) sends to the shared **Reverb** group so all world sounds sit in the same
space. That shared space is what makes the sounds feel like one game, so keep the sends roughly even
(about −10 to −12 dB). Open **Window → Audio → Audio Mixer** to tweak. What each effect does:

| Group | Effects | Why |
|---|---|---|
| Reverb | Highpass 250 Hz → Lowpass 5 kHz → SFX Reverb (2.8 s, dark, 60 ms pre-delay) → Chorus | One dark, slowly shimmering "space" tail shared by every world sound. The pre-delay keeps hits crisp. |
| SFX | Lowpass 12 kHz → Compressor (−14 dB, 30 ms attack) → Send to Music duck | Evens out the top end of samples from different libraries; light constant compression makes everything "breathe" together. |
| Announcer | Highpass 80 Hz → Lowpass 7 kHz → ParamEQ chest (110 Hz) → ParamEQ presence (2.6 kHz) → Distortion 0.3 → Compressor → light Chorus → SFX Reverb (1.9 s arena, no pre-delay) → Sends to three ducks | Epic robot PA. The robot character is baked by the Announcement Voice Pipeline's **Robot voice** section (robotised 82 Hz drone, body size 1.09, metal 0.7). The ducks pull Music and World (ambience) down heavily and the rest of SFX lightly while the announcer speaks. Tune it in `Scenes/Devs/RadioCommsTest` (plays pipeline recordings through this group; tick **Edit in Play Mode** in the mixer). |
| Music | Duck Volume | Dips under SFX and the announcer. |
| Master | Distortion 0.2 → Compressor (limiter) | Light saturation for warmth. Above ~0.3 it turns harsh. |

Exposed volumes for settings menus:
`MasterVolume`, `MusicVolume`, `SfxVolume`, `UiVolume`, `AnnouncerVolume`, `AmbienceVolume` (sits under SFX, so the SFX slider lowers it too). Player sliders are applied **on top of**
the value you set on these parameters in the mixer (slider 1 = your balanced value, lower = quieter), so balance
the mix freely in the mixer.

## Split screen

Every positional sound pans per player screen through `SplitScreenAudioSystem`. Tick
**Heard Everywhere** on a cue (UI, music, announcer) to skip that and play it flat.
The audio system creates itself at startup (`AudioBootstrap`); don't put AudioListeners
on cameras.

## Where the code lives

| Path | What |
|---|---|
| `Assets/Scripts/Game/Audio/Playback/` | `SoundCue`, `Sound.Player`, voice pool, bootstrap, `SoundLibrary` (loads every cue) + `SoundLoadGate` (match waits on it) |
| `Assets/Scripts/Game/Audio/Hooks/` | all `…Audio` hook components (one asmdef), grouped Ship / Weapons / PowerUps / World / Match / UI / Global |
| `Assets/Audio/GlobalAudio.prefab` | the always-on hooks (Addressable key `GlobalAudio`) |
| `Assets/Scripts/Game/Audio/Editor/` | Sound Monitor, cue Inspector, split-screen audit |
| `Assets/Scripts/Game/Audio/SplitScreen*.cs` | split-screen panning system |
| `Assets/Audio/Cues/<Feature>/` | cue assets |

## Player audio settings

- **Mute in background** — `AudioVolumes` sets `AudioListener.volume` to 0 while the window is unfocused (not in the Editor).
- **Output: Night mode** — lowers the master compressor threshold and adds make-up gain through the exposed
  `NightThreshold` / `NightMakeup` mixer parameters. Normal restores the authored values.
