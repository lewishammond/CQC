---
name: cqc-power-ups
description: >
  Read BEFORE building, changing or explaining CQC power-ups: the buoy spawner pickups, timed effects, ShipStat
  modifiers, the HUD row, the over-ship callout, the hologram shader and its juice assets, or the PowerUpVisualsDebug
  scene. Covers how to add a new effect, how to place spawners in a level, the asmdef layering and the rules.
---

# CQC Power-Ups

A power-up is a **spawner** (a buoy prop in the level) that hands a **PowerUpEffect** asset to the ship that
touches it. The effect applies **ShipStat** modifiers or runs code while it lasts. The ship's systems read those
stats; the HUD and callout show what is active.

## Data flow

```
PowerUpSpawner (PropScript, OnTouchStart)
  -> ShipPowerUps.TryApply(effect)          up to Capacity = 8 active, timers ticked in Update
     -> effect.OnStart(target)               StatBuffEffect: ShipStatModifiers.Add(effect, stat, add, multiply)
     -> EffectStarted / EffectRefreshed      events
        -> PowerUpCallout (over ship)        pooled text, stacks upward
        -> PowerUpHudUI (Player UI)          icon row, bar per effect
  ShipStatModifiers.Get(stat, base)          (base + sum add) * product multiply
     -> ShipMovement (TopSpeed, Acceleration, DriftMaxSpeed, HullRegen via ShipHealth)
     -> ShipShield (capacity, recharge rate, recharge delay)
     -> ShipShooting (EnergyRechargeRate, EnergyShotCost, passed to BulletWeapon energy)
```

- Expiry: `ShipPowerUps.Tick` calls `OnEnd`, which calls `ShipStatModifiers.RemoveAll(effect)`. Stacks are never
  summed by the same source; `RepickupPolicy.Refresh` resets the timer, `Extend` adds a full duration.
- Death: `ShipPowerUps` (IRespawnable) calls `EndAll()` and refuses `TryApply` until respawn. `ShipStatModifiers`
  calls `Clear()` on death.
- The spawner only uses the ship's `TryApply` result to decide whether to spend the pickup. A full ship (8 active)
  leaves the buoy ready.
- Respawn of the buoy is the prop `Cooldown` (`RespawnSeconds`), started on collect. `startReady` and
  `initialDelay` control the first pickup.

## Folders and asmdefs

| Asmdef | Folder | Notes |
|---|---|---|
| `CQC.Game.PowerUps` | `Scripts/Game/PowerUps/` | Gameplay. Refs Ship, Props, Physics, Lifecycle, Palette, Localization, Presentation. |
| `CQC.Game.PowerUps.Presentation` | `.../PowerUps/Presentation/` | View + juice + debug driver. Refs only Palette, InputSystem, DOTween, Shapes, URP. **No gameplay refs.** |
| `CQC.Game.UI.Player.PowerUps` | `Scripts/Game/UI/Player/PowerUps/` | HUD. Refs PowerUps and Player. |

Rules: Presentation must never reference `CQC.Game.PowerUps` or Ship. The spawner talks to its view only through
`IPowerUpSpawnerView` (`Configure`, `ShowReady`, `PlayCollected`, `SetRecharge01`). PowerUps must not reference
the UI assembly. `ShipStatModifiers` lives in `CQC.Game.Ship` (`Scripts/Game/Ship/`), not in PowerUps.

## Adding an effect

**Option A, a stat buff (no code):** Create one `StatBuffEffect` asset under `Assets/Data/PowerUps/Effects/`
(menu `CQC/Power-Ups/Stat Buff`). Set:
- `displayName`: a LocalizedString whose key is in the UI table (`Localization/Tables/UI Shared Data`, keys look
  like `PowerUp.SpeedBoost`). Add the English row through the localisation-tables-only workflow. No English in code
  or SO fields.
- `icon`: sprite for the buoy hologram and HUD row.
- `colour`: a `Superficial35Swatch`. This drives the callout, HUD bar and hologram.
- `duration` (seconds, min 0.1) and `repickup` (Refresh or Extend).
- `modifiers`: each entry is `stat`, `add` (applied first, 0 = none) and `multiply` (applied after, 1 = none).

**Option B, custom behaviour:** subclass `PowerUpEffect` (abstract ScriptableObject) and override
`OnStart(in PowerUpTarget)`, `OnTick(in PowerUpTarget, dt)` and `OnEnd(in PowerUpTarget)`. `PowerUpTarget` gives
`PowerUps`, `Stats`, `Health` and `Ship`. Undo everything in `OnEnd`; it also runs on death and `OnDestroy`. Keep
it allocation-free per tick.

**ShipStat:** `Scripts/Game/Ship/ShipStatModifiers.cs`. Append new members **at the end of the enum only**. The
values are stored in the effect assets as integers, so inserting or reordering silently rewires every buff. Then
read the stat at the consumer with `m_Stats.Get(ShipStat.X, baseValue)` (guard for null, as the existing consumers
do). The current values: 0 TopSpeed, 1 Acceleration, 2 DriftMaxSpeed, 3 HullRegenPerSecond, 4 ShieldCapacity,
5 ShieldRechargeRate, 6 ShieldRechargeDelay, 7 EnergyRechargeRate, 8 EnergyShotCost.

Existing assets: `SpeedBoost`, `ShieldBoost`, `WeaponEnergy` (stat buffs), `Heal` (a regen buff on stat 3, not an
instant heal).

**Tests:** add to `Assets/Tests/EditMode/PowerUps/` (`ShipPowerUpsTests.cs`, `ShipStatModifiersTests.cs`) for pure
stacking logic.

## Placing spawners in a level

Spawners are the `PowerUpBuoy.prefab` pickup prop (`Assets/Prefabs/Props/Pickup/`), not a hand-built object.
Place copies with the Level Editor (see `cqc-level-editor`). Per copy, set on the `PowerUpSpawner` component:
- `Effect`: the PowerUpEffect asset. Blank = the buoy never gives anything.
- `Respawn` time (`Cooldown` on the prop): seconds after a collect before it is ready again.
- `Start Ready` / `Initial Delay`: untick Start Ready to wait the delay (0 = one full respawn time).

Do not edit the prefab for per-level values; change the placed instance.

## Changing the look

- **Hologram juice:** `Assets/Data/PowerUps/PowerUpJuice.asset` (`PowerUpJuice`). Holds idle emission, glitch
  blips, the smash/CRT switch-off timings, the shockwave radii and thickness, recharge alpha, and the respawn switch-on.
  `PowerUpBuoyView` reads these at runtime.
- **Callout juice:** `PowerUpCalloutJuice.asset`. Font (Oxanium SemiBold), height, outline, flash colour, sorting
  order (515; damage numbers use 520), anchor height, stack spacing, pop/hop/hold/exit timings.
- **HUD juice:** `PowerUpHudJuice.asset`, used by `PowerUpHudUI`.
- **Shader:** `Assets/Shaders/PowerUpHologram.shader` (`CQC/PowerUp/Hologram`). Driven by a MaterialPropertyBlock
  from `PowerUpBuoyView`: `_IconTex`, `_Tint`, `_Emission` (HDR, above 1 blooms), `_PowerOn`, `_Glitch`, `_Flash`,
  `_Dim`, `_IconAlpha`, `_Recharge`, `_RechargeAlpha`. Layout (`_FrameRadius`, `_DashCount`, `_IconScale`,
  `_ArcRadius`, scanlines, ghosting) is set on the material. The shader is transparent, additive (`SrcAlpha One`),
  no ZWrite.
- Do not hard-code colours. Use `Superficial35Palette` / `Superficial35Swatch` only.

## Debug scene

`Assets/Scenes/Devs/PowerUpVisualsDebug.unity` with `PowerUpVisualsDebugDriver` (Presentation namespace). Keys:
- `1`: collect every buoy (smash and switch-off).
- `2`: respawn every buoy with the animated switch-on.
- `3`: respawn every buoy instantly.
- `Space`: toggle the sweeping dummy ship (passes buoys on a ping-pong path and collects them in range).

## Sorting

- Buoy ring (the prefab's ring object) at sorting order **-1**.
- Ship at **0**.
- Hologram and shockwave render above the ship.
- Callout is 515 (`PowerUpCalloutJuice.sortingOrder`).

## Rules

- Superficial35 colours only, for code, scenes and generated art. Debug overlays and gizmos are exempt.
- No English in code or SO fields. Player-facing names go through the UI string table as LocalizedString.
- No per-frame allocations. `ShipPowerUps` uses a fixed array of 8 structs; the callout pools 3 texts and HUD
  pools `Capacity + 2` plates. Keep it that way.
- No `Resources.Load`. Use serialized refs.
- Keep `.meta` files paired with new assets.

## Testing

- EditMode (`Assets/Tests/EditMode/PowerUps`): `ShipPowerUpsTests`, `ShipStatModifiersTests`.
- PlayMode (`Assets/Tests/PlayMode/PowerUps`): `PowerUpSpawnerTests`.
- Run PlayMode tests through the Unity pipeline with `--async_tests`, and poll `test_status` for the result. A
  synchronous PlayMode run over the pipeline hangs the Editor.

## Spawner profile
`PowerUpSpawnerProfile` (`Assets/Data/PowerUps/PowerUpSpawnerProfile.asset`, on the buoy prefab) holds the shared respawn time, start-ready and initial delay. When a spawner has a profile, it overrides that spawner's own fields and Cooldown; clear the profile on a copy to give it its own timing.

## Bots and placement (implemented)
- `PowerUpEffect.AiRole` (`PowerUpRole`: Speed / Defence / Heal / Offence) tells bots what an effect is for. Set it on
  every new effect asset. Current: SpeedBoost Speed, ShieldBoost Defence, Heal Heal, WeaponEnergy Offence.
- `PowerUpSpawner.All` is a static registry of enabled spawners (`[AutoStaticsCleanup]`).
- AI side lives in `AI/Ship/Implementations/PowerUps/` (asmdef `CQC.Game.AI.Ship.PowerUps`, refs PowerUps; PowerUps
  never references AI). `PowerUpAdvisor` = pure rules (need per role, skill-scaled detour range 12–32 m, desire);
  `PowerUpObjective` = `IPublicTrackable` added on demand to a spawner; nodes **Power-Ups/Ready Power-Ups** (Targets;
  ready, in range, not already active, none while `MaxActive` (1) effects run) and **Power-Ups/Power-Up Desire**.
- `ShipCore.utilityai` Movement brain: **Grab power-up** (weight 1.6, Commit 1 s, Cooldown 6 s, action
  `Assets/Data/AI/Actions/GrabPowerUp.asset` = GoToObjective pass-through, Travel stance). Stays below KOTH hill
  options (1.6–2.2) and flag play. Difficulty scales through skill in `PowerUpAdvisor`, not By Difficulty nodes.
  Tune anti-OP knobs there: `DetourRange`, `Desire` interest, `MaxActive`, the utility's weight/cooldown.
- Levels: BlackglassReach_CTF (Shield centre; Speed, Heal, Weapon mirrored p ↔ −p) and BlackglassReach_KOTH
  (Shield, Speed, Heal, Weapon pairs between hills, none inside hills). The map is point-symmetric; keep new buoys
  mirrored. Tests: `PowerUpAdvisorTests`.

## Sim tuning results (2026-11-08, cqc-sim-harness)
- Batches: `KothPowerUps_AB` / `CtfPowerUps_AB` (variant "Off" = profile `startReady` false + `initialDelay` 100000,
  in memory only), `*_On` = power-ups on only. Start runs from an empty scene (a dirty level scene raises a save dialog
  that blocks the pipeline).
- KOTH: no metric moved beyond noise; bots barely detour (2–5 deliberate grabs per 8 matches, ~55 pickups mostly
  Speed in passing). Grab weight 1.3 → 1.6 changed nothing. Softer desire falloff only lifted grabs 2 → 5 and hinted at
  snowballing (top score share 0.36 → 0.45), so it was reverted. Next lever if wanted: `ReadyPowerUpsTarget.MaxActive`.
- CTF: bots grab a lot (~57 grabs / 8 matches). Kills/min 2.38 (off) → 1.88 (on); Defence in-fight need 0.5 → 0.3
  gave 1.98 ± 0.25. Shield pickups (~55) are mostly fly-through at the centre buoy, so the remaining drop is the
  ShieldBoost effect strength, not the AI. Captures unchanged (18 vs 16).
- Fixed: `PowerUpCallout` pool was created in the active scene and died when it unloaded (thousands of
  MissingReferenceExceptions in CTF); it now lives in the ship's scene and rebuilds if destroyed.
