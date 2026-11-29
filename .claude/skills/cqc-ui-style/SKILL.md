---
name: cqc-ui-style
description: >
  Read BEFORE designing, building or changing any player-facing UI or presentation in CQC: HUD elements,
  overlays, announcements, banners, countdowns, scoreboards, kill feed, pickups and popups, pause, respawn or
  end-of-match screens, in-match panels, world-space labels or markers on ships, screen dims, flashes or tints,
  and any UI animation or juice. Covers colour roles, shapes, type, motion, layout per UI type and impact tiers,
  distilled from the match intro and the menus.
---

# CQC UI Style Guide

These rules came from many rounds of feedback on the match intro. Follow them for any new UI, so the user doesn't have to
re-explain them. When a rule conflicts with a direct request, the request wins; mention the conflict briefly.

## 1. Principles
- **Borrow from the menus.** Reuse their sprites, palette roles, font and motion values; never invent a parallel style.
  Before designing, screenshot the nearest menu (`playModeStartScene` → e.g. `Assets/Scenes/Menu/GameModeSelect.unity`,
  `ScreenCapture.CaptureScreenshot` into project `Temp/`).
- **One motif per screen.** Pick one shape idea and repeat it across the screen. For example, the intro uses lock-on
  brackets plus dashed rings.
- **Coherence over novelty.** If an effect breaks these rules, cut it, however cool it is.
- **Juice through timing.** Use staggers, settles and one climax, not extra textures, colours or wobble.
- **Readable first.** Text never sits on busy art without a plate, and nothing important hides a ship.

## 2. Colour (Superficial35 swatches only)
| Role | Applies to | Source |
|---|---|---|
| Player | Anything a player owns: markers, labels, score rows, lights | `IPlayer.PlayerColor` |
| Mode / context | Anything the mode or system owns: frames, accents, timers, banners | `GameModeDescription.ThemeColor`; `Superficial35Palette.Primary` (Cyan) with no mode |
| Text | White headings; `Superficial35Palette.Text` (Ice) secondary lines; `TextMuted` (Mist) hints | palette roles |
| Panels | `BackgroundElevated` at ~0.6 alpha over gameplay; a Black shadow plate (0.6 alpha) 8px down | — |
| Dim / tint | The darkest swatch sharing the context hue; never neutral grey | `MatchIntroOverlay.DeepShade` |

- Need a shade? Use `Superficial35PaletteUtility.Nearest`. Never lerp to an off-palette value.
- Keep colour meaning stable: no per-beat or per-state rainbows, and no "white means final" accents.
- Orange is reserved for the transition wipe edge.
- Playlist-owned UI (standings, totals) has its own context colour and icon (Cyan + the list icon, set on the
  feature's juice asset), never the colour or icon of the mode just played.

## 3. Shapes and type
- **Plates and frames:** the 9-sliced pixel sprites `Assets/Sprites/UI/MapSelect/PixelPlate.png` and `PixelFrame.png` at native
  pixel size (`Image.pixelsPerUnitMultiplier = 1`), giving 4px outlines like the menus.
- **Strokes:** UI brackets and rules use 8 ref px (1080p reference, canvas scaled by height). World markers scale with
  their subject: stroke ≈ 7% of the radius, dashed rings 16 dashes plus a faint inner ring.
- **Type:** Oxanium. SemiBold for headings, Medium for body. Headlines in caps (`ToUpperForLocale`). Centre with
  `TextAlignmentOptions.CenterGeoAligned` so caps sit optically centred. Autosize text that must fit a plate.
- **Text:** every string comes from a String Table (`TextTables.Ui(key)`/`LocalizedString`); no English in code.
- **Avoid:**
  - textured or pixel-noise fills
  - decorative divider lines and stripes
  - a framed box/card around a short centred message (rejected on the join screen). Put the headline in a Cyan
    title plate that hugs the text (MapSelect map-name style: 96px, dark text) and let the rest sit on the background
  - labels that repeat menu wording (e.g. "WIN CONDITION")
  - brackets locking and jolting around an empty box as a build-up (rejected on the results screen). For a
    drumroll before a reveal, cycle the contenders' names through the open banner in their colours, slowing on the
    beat grid until it stops on the winner. Only drumroll an outcome nothing on screen has given away yet: reveal
    the winner first and fill in the other places after (a bottom-up reveal followed by a drumroll was rejected)
  - colour-blocked fills: solid player/mode-colour banners, filled badges or full-height colour bars with dark text
    read as cartoony (rejected on the results screen). Use dark plates and let colour be a thin accent: an edge
    strip, a slim bar, a frame on the winner only, coloured place text. The Cyan title plate is the one exception
  - visible floating decorations (e.g. orbs). Exception the user asked for: confetti for the playlist champion only,
    as pixel-square chips in the champion's colour, its lighter swatch and white, behind the plates

## 4. Motion
- **Easing:** `OutCubic` in and `InCubic` out. `OutBack` is allowed once per element, for a "lock" or "slam".
- **Entrance (menu standard):** fade + slide up 18px over 0.28s, parts staggered 0.04s. Exit: 0.16s, reversed.
- **Sequenced moments** start on a shared beat grid: 0.5s beat, quarter-beat starts (`MatchIntroTiming.OnGrid`). That
  keeps them rhythmic and audio-ready.
- **Text reveals** roll letters like the join-menu drum (`TextRoll`). Numbers roll through a clipped slot (`RectMask2D`).
- **Secondary info** gets its own beat, after the primary element has settled.
- **Stepped/pixel motion** is only for transitions; reuse `SceneWipeGraphic` (navy curtain, stepped orange edge).
- **Never:**
  - camera punches, shakes or roll (they desync across split-screen views)
  - jumping or bouncing world markers
  - drifting text
  - per-view out-of-sync effects

## 5. By UI type
| Type | Placement | Look | Motion |
|---|---|---|---|
| **Full-screen moment** (intro, round start, match end) | One Screen Space Overlay canvas for the whole screen, not one per view. Dodge ships via `MatchIntroOverlay.AvoidScreenPoints`. | Plate + frame in the context colour; the bracket motif; dim tinted to the context. | A beat-grid sequence with one climax, then hand back. Hide the HUD during it (CanvasGroup) and fade it in after. |
| **HUD element** (health, score, timer) | Inside each player's split view, respecting `SplitScreenPlayerUiManager` padding. | Small plates; player colour for ownership. | Menu entrance on spawn. Value changes get a small settle (≤1.15×), never a shake. |
| **Popup / feed** (kill feed, pickups, +1) | The view's edge or near the subject; never centre-screen. | A compact plate with a player-colour accent. | Menu entrance, hold, exit. Stack with a stagger. |
| **World-space marker** (ship labels, rings, pointers) | Follows the subject; upright on the XY plane; never rotates with the ship. | Player colour; dashed ring + slot label above + callsign below. | Lands with a spin-down + shockwave; leaves with an outward burst. Fades to ~12% under full-screen panels. |
| **In-match panel** (pause, results, settings) | Centred in the view or on the full screen. | Menu panels as-is: plates, frames, Cyan focus. | Menu entrance and stagger, exactly like the menus. |

## 6. Impact tiers
- **Climax** (one per sequence, e.g. GO):
  - the element bursts into a wide context-colour bar
  - the word slams in from 1.6× (`OutBack`)
  - a context-colour flash (~0.2)
  - two rectangular shockwaves
  - brackets fling to the corners
  - world markers burst outwards
  - the arena "powers on"
- **Accent** (important beats, e.g. the last count): settle from 1.35×, with the motif kicked ~2× harder.
- **Normal** (routine updates): settle from ≤1.15×, or the motif pulsing in place.
- **World reactions** are presentation-only and subtle (background dim or wake flicker via
  `SpaceBackground.SetPresentationDimming`, light-only effects). They never touch physics or gameplay.

### Damage numbers (user exception)
The plain popup version (dark plate, pilot strip, white text, menu entrance) was rejected as "far too plain", and a
hand-made pixel-glyph font as "too arcade". The agreed middle ground (`DamageNumberJuice`, `DamageNumberDrawer`):
- Jersey 15 digits (Oxanium and Pixelify Sans were rejected: off-style / hard to read) with a hard black TMP
  outline and a solid Ink underlay drop, the same for every tier (coloured drops were disliked). One flat palette
  swatch per hit size on the face: Ice, Yellow, Gold, and **Red only for the kill** (strobing White). No gradients,
  no off-palette colours, no plate.
- Light pixelation: position, scale, sparks, cross and rings snap to a 1/16-unit grid and step their scale/stroke,
  without going to hand-drawn pixel glyphs (that read as too arcade).
- Each number pops out of the impact point (white flash, spring overshoot), hops to a slot above the ship and holds,
  then blinks out. The kill slams in from 1.6x (OutBack). Combos count up on the number already showing.
- Every hit throws square sparks and a white cross flash; Accent and kill hits add ring shockwaves and a light pulse.
- Still no camera shake and no drifting text.

### Player status HUD (user choice)
The agreed health/shield/weapon HUD is a **pip rail** (`PipRow`, `PlayerHudJuice`, in `Assets/Scripts/Game/UI/Player/Hud/`). It
was picked from a contact sheet over a bar plate, ship-side arcs and a hybrid.
- Top-left of each view: a shield row (Blue, Ocean while rebooting) over the hull row (Red), with a slim weapon-charge row
  (Yellow) under them, all on a faint Ink plate. Lit pips are pushed slightly into HDR so they bloom like the rest of
  the match.
- **Straight rectangular pips with gaps.** Slanted staircase ticks were rejected as hard to read.
- **No player-colour edge strip on the plate.** It was rejected; ownership is already clear from the split view.
- Lost pips flash white, pop and throw square sparks, and the row settles ≤1.1x. Critical hull steps Red / Wine. A
  restored shield and a full weapon sweep a white flash along the row. Rows tick in on spawn and respawn once the HUD is
  visible.

### Split-view HUD layout (user choice, 2026-11-11)
- In any split view that isn't full width, the per-view HUD hugs the view's **outer** screen edge. Views on the left
  use the left edge, and right-column views (P2/P4, P2 in 2-player left/right) mirror to the right. The inner corners
  stay clear for shared HUD where views meet: the minimap (centre / empty 3P slot), the team score (top centre) and
  the match clock (bottom centre).
- **Top outer corner:** the player's own status (pip rail, then the power-up row). **Bottom outer corner:** mode info
  (place, then kills / hold time along the bottom edge). Stacking under the pip rail was rejected, and so was padding the HUD away from the centre.
- Mechanism: `HudStackArranger` on the player HUD's SafeArea and a `HudStackItem` (edge, order, mirror content) on
  each block (`Assets/Scripts/Game/UI/HudLayout`). New per-view HUD blocks need a `HudStackItem`. Code-built rows
  implement `IHudStackClient` (see `PowerUpHudUI`). A full-width view (1 player) keeps the authored layout.

### Menu input and hint bars (user request: consistency pass)
- **Back everywhere:** every screen that can go back handles Cancel (B / Esc) and shows `[Input:UI/Cancel] Back`.
  Show the hint only while Back actually goes somewhere (e.g. Game Mode Select only with a playlist; Join only while
  nobody has joined). Playlist's Back returns to Map Select and undoes the last add.
- **One device's glyphs:** shared-screen hints use `EventSystemGlyphText` or `GenericInputGlyphText` with Follow Last
  Used Device, both driven by `LastUsedInputDevice`. Never list "Enter / A". Even the empty Join screen's "[input] Join"
  shows one glyph for the last-used device: playtests found "Y / A / X / B JOIN" confusing (2026-11-18). Headings name
  the action ("JOIN THE FIGHT"), not the state ("NO PLAYERS CONNECTED").
- **Hints match the input:** value changes and map browsing step on left/right navigation (stick, D-pad, arrows, A/D),
  hinted as `[Input:UI/Navigate:left,right]`. Don't hint `UI/Previous`/`UI/Next` for them.
- **Mouse parity:** every actionable hint gets a `PromptClick`, and "◀ value ▶" labels get a `ValueClickStepper`.
  Per-player screens (Join, name entry) stay device-owned.
- **Focus never dies:** each menu screen restores a selection when it's null (after a background click), so a pad or
  keyboard always works.

## 7. Building it
- **Tunables:** every timing, size and strength lives on a per-feature juice ScriptableObject in `Assets/Data/<Feature>/`
  (model: `MatchIntroJuice`). Nothing is hard-coded.
- **Experiments** go behind a bool on that asset ("EXPERIMENT: … Untick to revert"), so they're easy to roll back.
- **No `Resources`:** use serialized refs, or build the UI in code from the juice asset.
- **Tweens:** unscaled DOTween with `SetId`/`SetLink`; kill them on destroy.
- **No per-frame allocations:** prebuild text frames, as `TextRoll` does.
- **Shapes:** use Shapes **components** (`Disc`, `Line`) for world shapes; immediate-mode discs don't draw under the 2D
  renderer (immediate text is fine).
- **Debug scene:** give each feature one that skips the match flow, like `Assets/Scenes/Devs/MatchIntroDebug.unity` (R to
  replay). Check 1, 2 and 4 players.
- **Comparisons:** when the user is choosing between options, show them side by side (a contact sheet). Once they pick,
  delete the losers and any style switch.

## Reference implementation
The match intro, in `Assets/Scripts/Game/UI/MatchIntro/`:
- `MatchIntroOverlay`: full-screen layer, card, countdown, GO climax
- `MatchIntroSequence`: beat-grid orchestration
- `ShipIntroTagDrawer`: world markers
- `BracketFrame`: the motif
- `TextRoll`, `MatchIntroTiming`, `MatchIntroJuice`

The match results screen, in `Assets/Scripts/Game/UI/MatchResults/` (debug scene `Assets/Scenes/Devs/MatchResultsDebug.unity`):
- `ResultRow`: dark row plate with edge strip, slim score bar, count-up slot, +points chip and place-change moves
- `MatchResultsOverlay` / `MatchResultsScreen` / `MatchResultsJuice`: same split as the intro
