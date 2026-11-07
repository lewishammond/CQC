---
name: cqc-level-editor
description: >
  Read BEFORE building, editing, checking or explaining CQC levels or level props: placing asteroids, nav beacons,
  gates, satellites, cargo, debris or stations; asteroid fields; spawners; arena size; King of the Hill zones and
  other level markers; prop art (placeholders, real art, height maps, destruction maps, fracture, static/dynamic
  physics); level validation; map-select previews; or playing a level with bots. Covers the Level Editor window,
  the LevelEditorApi agents call through `unity command eval`, the art drop folder and the rules.
---

# CQC Level Editor

A level is a Unity **scene** under `Assets/Scenes/Levels/`, found through a `MapVariant` (Assets/Data/Maps) and
loaded additively via the Addressables **Levels** group. Everything in it hangs under one **`LevelRoot`**:

```
Level (LevelRoot)
├─ Arena      ArenaBounds (+ ArenaBoundsEnforcer, Background)
├─ Spawners   StartingSpawner per player id 1–8 (ship nose = spawner's +X)
├─ Markers    LevelMarker (role: ObjectiveZone / Checkpoint / FlagBase, radius, index; FlagBase index = team 1 A / 2 B;
│             ObjectiveZone = King of the Hill hill, index 0.. shown as "Hill 1.."; Fixed selection uses the lowest)
└─ Props      LevelProp (+ AsteroidField parents)
```

Humans use **CQC ▸ Level Editor**, a tab bar with one page at a time (badges show check problems per tab):
**Props** (brush Place / Scatter / Erase, palette, selected prop's art: looks, placeholder, height map, bake),
**Spawners** (P1–P8 chips that select/frame, Place Player Starts, Place Respawn Points, ring layout; click to place,
drag to aim), **Objectives** (cards for Flag Base A / Flag Base B and King of the Hill Hill Zones (plus a hill list with Select / Delete) with placed status,
"needed by this map's modes", Place / Select, shared radius slider), **Level** (arena radius, map preview, checks).
The selected placed props (look, flip, key colour) show in a bar pinned at the bottom. Tab state is
`LevelEditorState.tab` (`EditorTab`); the Spawners/Objectives tabs activate the `Spawner`/`Marker` brush modes. Starting
spawners draw as player-coloured arrows (P1–P8); respawn points (plain `ShipSpawner`, any number,
`LevelRoot.GetRespawnPoints`) as grey arrows. Respawns use both kinds.
Agents use **`CQC.Game.Levels.Editor.LevelEditorApi`**: the window calls the same methods, so results match.

**It is a level editor, not a prefab editor.** Components, colliders, physics, scripts and their values are edited on
the prop prefabs with Unity's normal prefab tools; never rebuild those in the window or API.

## Units and axes
- 2D on the **XY plane**, PhysicsCore2D (never Rigidbody2D/Collider2D). World units; **1 ship = 1.28 units = 128 px** at 100 PPU (`PropUnits`).
- Prop sizes are in **ships**. One player's full-screen view is about 36 × 20 units (`LevelRoot.PlayerViewHalfHeight` 10.2).

## Props are prefabs
A prop is **any prefab with a `LevelProp` on its root** (palette group = `LevelProp.Category`). Ours live in
`Assets/Prefabs/Props/<Category>/`, but a prefab made anywhere works: drop it on the palette (or
`MakeProp(prefab, category)`) to add the `LevelProp`. Placed copies are **prefab instances**: prefab edits reach them,
and per-copy changes are normal overrides. A copy's own fields are only `flip` (mirrors the art; the collider is
mirrored at runtime in `Awake`) and `keyColour`.

- **Looks** = separate prefabs named `<Name>_<n>` in the same folder (`GetLooks`, `LookGroup`). Art added to an
  existing prop becomes a **Prefab Variant** of its first look, so components/scripts on the base reach every look.
  Placing picks a look at random; `[` `]` or `ChangeLook(copy, ±1)` swap a copy's look (keeps overrides).
- **Switches** are just components: `PhysicsPose` (Static/Dynamic), `OutlineArea` collider, `DestructionObject`
  (pixel destruction; its EdgeFalloff/IndestructibleCore drive the map), `BreakableObject` (fracture; + `ImpactReceiver`
  when there's no pixel destruction = shatter on first hit). `PropBehaviour.Of(go)` reads them. New props start with
  `PropCategoryDefaults.Behaviour(category)`.
- **Baking** (`PropBaker`, editor only; `Bake(prefab, force)`, `BakeAllStale()`): generated height map (Roundness /
  Bumps on `LevelProp`, `SetHeightMap`; a hand-made `<art>_Height.png` wins) attached as the sprite's `_HeightMap`,
  destruction map, Physics Pose mass from opaque pixels × `MassPerPixel`, and the `OutlineArea` from the sprite's
  physics shape **when the art changed**, unless **Custom Collider** is ticked on the `LevelProp`. Saving a prop prefab
  with new art or settings re-bakes it automatically.
- **Key colour**: pure magenta `#FF00FF` pixels are replaced by `KeyColour` (gates' team colour) in the
  `PixelHeightLit2D` shader when `UsesKeyColour` is on.
- **Scripted props** (pickups, pads, mines…): subclass **`CQC.Game.Props.PropScript`** in a **runtime** asmdef
  (Unity can't add components from Editor-only assemblies) and add it to the prefab like any component. Hooks:
  `OnTouchStart/OnTouching/OnTouchEnd(Transform other)` within `TouchRadius` (0 = prop half-width), `OnHit(ImpactInfo)`,
  `OnCut()`; `TryUse()` gives a cooldown. Category `Pickup` starts with no body (fly-through) and a ring placeholder.

### Stations
- **Station** = single pieces (hub, core, truss, strut, habitat, habitat ring, solar panel, docking pad, cargo pod,
  dish, tank; placeholders today) in `Assets/Prefabs/Props/Station/`.
- **StationLayout** = whole stations in `Assets/Prefabs/Props/StationLayout/`: root is a piece instance (category
  overridden to StationLayout) with nested piece instances as children (trusses sort 0, modules 1, root 2). Hidden
  from the palette's "All" tab (`PropCategoryDefaults.HiddenFromAll`); both categories place upright and unflipped
  (`IsStation`). Make new ones as normal prefabs; replacing a piece's art updates every layout.

### Adding art and placeholders (zero manual steps)
- `CreatePlaceholderProp(name, category, spec?)` (window: **+ New Placeholder**) draws pixel art into
  `Assets/Art/Props/_Placeholders/<name>.png` and makes a prop prefab with the category's components.
- Save PNGs as `Assets/Art/Props/<Category>/<Name>[_<n>].png` (Category = PropCategory name, plural OK), or drop them
  on the palette / a prop's tile. `PropArtPostprocessor` → `ImportArt`: art a prefab already shows is re-baked; art
  named after a **placeholder** prop replaces its sprite in place and **deletes the placeholder file** (so it never
  ships); art named after a real prop becomes a new look; anything else becomes a new prop prefab.
  `ReplaceArt(prefab, sprite)` does the swap directly.
- Don't name art `*_Height`, `*_HeightBaked` or `*_DestructionMap` (bake outputs/helpers). PNG only.
- Validation lists how many placed props still use placeholder art (info only).

### Lighting
- Every level holds one instance of `Assets/Prefabs/Levels/LevelLighting.prefab`: a dim Global Light 2D (ambient),
  a far-off **Key Light** (Point, normal maps on) that gives props one shared light direction, and
  `HeightShadowLights2D` (self-shadow + cavity). Tune lighting on that prefab so every level follows; `Game.unity`'s
  own global light is disabled because the level supplies it.
- `PixelHeightLit2D` treats Global lights as directionless ambient; only Point/Spot lights shade the height map.
- Never paint lighting into prop art (copies are rotated at random, so painted highlights point every which way).
  Placeholders are drawn unshaded.

### Asteroids
- Rock prefabs carry `AsteroidSpin` (slow, wobbling spin; per-copy seed from position, driven by the Burst
  `AsteroidSpinSystem` before each physics step; dynamic rocks ease back to their spin after hits, static ones turn
  kinematic).
- Toughness lives on `DestructionObject`: `destructionMultiplier` (hole size for every hit), `minImpactSpeed` (slower
  non-projectile hits leave no mark) and `fullImpactSpeed` (rams dig a full hole only at this speed). Projectiles
  always dig. `PropCategoryDefaults.ApplyAsteroid` sets the asteroid defaults (0.6 / 6 / 18).

## Calling the API from an agent
`unity command eval` wraps code in a method body: **no `using` lines**, fully qualify types. Take the editor lock
(`Temp/unity-editor.lock`) first. Calls that bake or place many props can outlive the pipeline's 5 s reply window
("Main thread operation timed out"): the work still finishes — wait a few seconds and query again.

```csharp
UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Levels/TestLevel.unity");
CQC.Game.Levels.Editor.LevelEditorApi.EnsureLevelRoot();                 // adopt existing arena/spawners
CQC.Game.Levels.Editor.LevelEditorApi.EnsureArena(45f);
CQC.Game.Levels.Editor.LevelEditorApi.LayOutSpawnersOnRing(4, 0.6f);     // fair start, facing centre
CQC.Game.Levels.Editor.LevelEditorApi.AddHill(new UnityEngine.Vector2(0, 0), 8f);          // KOTH hill, next free number
CQC.Game.Levels.Editor.LevelEditorApi.AddFlagBase(new UnityEngine.Vector2(-30, 0), CQC.Game.Teams.TeamId.A, 6f); // CTF base
var rocks = CQC.Game.Levels.Editor.LevelEditorApi.GetProps(CQC.Game.Props.PropCategory.Asteroid);
var field = CQC.Game.Levels.Editor.LevelEditorApi.AddField(new UnityEngine.Vector2(-20, 15), 12f, rocks);
CQC.Game.Levels.Editor.LevelEditorApi.BakeField(field);                  // deterministic per field.Seed
CQC.Game.Levels.Editor.LevelEditorApi.PlaceProp(CQC.Game.Levels.Editor.LevelEditorApi.FindProp("Gate"),
    new UnityEngine.Vector2(10, 8), 0f, -1, false, CQC.Game.UI.Palette.Superficial35Palette.Red);
UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
return CQC.Game.Levels.Editor.LevelEditorApi.Describe();                 // text summary + validation
```

Background sky: Level tab ▸ Background (theme picker, New Theme = copy of current into `Assets/Data/Backgrounds`, inline theme
editor). API: `GetBackgroundTheme()`, `GetBackgroundThemes()`, `SetBackgroundTheme(theme)`, `CreateBackgroundTheme(name, basedOn?)`.

Other calls: `GetProps(category?, search?)`, `FindProp(name)`, `GetLooks`, `PrefabOf(copy)`, `CreatePlaceholderProp`,
`ImportArt(path)`, `ReplaceArt`, `MakeProp`, `Bake(prefab, force)`, `BakeAllStale()`, `SetHeightMap(prefab, round, bumps)`,
`Scatter(prefabs, centre, radius, density, minShips, maxShips, seed)`, `EraseProps`, `PropAt`, `ChangeLook`, `SetFlip`,
`SetKeyColour`, `AddSpawner(pos, facing?, id)`, `AddRespawnPoint(pos, facing?)`, `AddHill(pos, radius)`, `NextFreeHillIndex(root)`, `EnsureArena(radius)` (also resizes),
`Validate()` / `ValidateMap(variant)`, `GeneratePreview()`, `PlayLevel(humans, bots, mode?)`.

## Checks, preview, play
- `Validate()` returns a `LevelValidationReport` (errors / warnings / info, `ToString()` for text): Level Root,
  arena, ≥ `Map.MaxPlayers` spawners inside the arena and clear of props, marker roles every mode using the map
  requires (`GameModeDescription.requiredMarkerRoles`, e.g. King of the Hill → ObjectiveZone, Capture the Flag →
  FlagBase), Capture the Flag bases (exactly one for team A and one for team B, inside the arena; errors when a mode on
  the map needs them, warnings otherwise; warns when a base is nearer the other team's spawners), King of the Hill hills
  (`ValidateHills`: ≥ 1 hill, unique numbers, fully inside the arena — errors when a mode needs them; warnings for
  < 2 hills, hills overlapping each other or a spawner, and a static prop on a hill's centre), Addressables entry,
  stale prefab bakes, copies that are not prefab instances; placeholders are info only. `LevelValidationTests` runs it for every map.
- New levels: File ▸ New Scene ▸ **CQC Level** (`Assets/Settings/LevelSceneTemplate.scenetemplate`, from
  `Assets/Scenes/Levels/Templates/LevelTemplate.unity`): Level Root, arena r50, background, `LevelLighting` prefab
  instance, camera, 4 spawners.
  Then add a Map Variant and the Addressables "Levels" entry.
- `GeneratePreview()` saves the map-select picture: a plain camera shot of the level's capture area
  (`LevelRoot.PreviewArea`, 16:9; set with `SetPreviewArea(centre, width)`, width 0 = frame the arena), without the
  arena edge or any overlay, averaged to 480×270 and snapped to Superficial35. Saved to
  `Assets/Art/Maps/<Variant>_Preview.png` and set as the variant's preview. In the window, "Show capture area" draws
  the area in the Scene view (drag centre to move, corner to resize) and a live thumbnail updates as the level changes.
- `PlayLevel(1, 3)` saves open scenes and plays through LoadingScene with bots (needs an implemented mode listing the map).
  Screenshot in play mode with `ScreenCapture.CaptureScreenshot("Temp/x.png")`, read it, delete it.
- `LevelRoot` scales the level to ships (players + bots) on load via `IRequiresCombatantCountSetup`:
  `PlayerCountGate` children and optional arena growth.

## Rules
- Change levels through `LevelEditorApi` (Undo, dirtying, component switches stay consistent); don't hand-edit scene YAML.
- King of the Hill: place **hills** with `AddHill(pos, radius = 8)` (next free Objective Zone index, named
  "Hill N") or the Objectives tab's Hill Zone card (the brush places through `AddHill`); the tab lists every hill
  with Select / Delete, the inspector shows "Hill number" (index + 1). Use 2+ hills (Random selection moves between
  them; Fixed uses Hill 1), radius ~8–10, apart from each other and off spawners, with an open centre. At match prep
  the `KingOfTheHill` mode turns each marker into a `HillZone` prefab (`HillSpawner`,
  `Assets/Prefabs/Props/Hill/HillZone.prefab`). Never place HillZone prefabs in levels by hand. Levels:
  `BlackglassReach_KOTH` (centre + 4) and TestLevel (centre + 2). `Scatter` keeps every marker's whole radius clear.
- Capture the Flag: place one **Flag Base** per team with `AddFlagBase(pos, TeamId, radius)` or the Zone brush
  (Marker = Flag Base, then pick the Team; the radius is the capture area). The marker inspector shows a Team
  dropdown instead of the raw index, and the gizmo is blue (A) / red (B), labelled "Flag Base A/B". At match
  prep the `CaptureTheFlag` mode turns each marker into a `FlagBase` prefab (`FlagBaseSpawner`), which spawns
  its team's flag. Never place Flag prefabs in levels by hand.
- Colours: Superficial35 only (magenta key colour is a shader sentinel, never shown).
- Bakes happen in the editor, never at runtime. Placeholder art is deleted once real art replaces it.
- Keep this skill up to date when the API, conventions or checks change.

## Files
Runtime `Assets/Scripts/Game/Levels` (LevelRoot, LevelMarker, PlayerCountGate) and `Assets/Scripts/Game/Props`
(LevelProp, PropScript, PropCategory/PropBehaviour, AsteroidField). Editor `Assets/Scripts/Game/Levels/Editor`
(LevelEditorApi + .Props, LevelEditorWindow + .uss, PropBrushTool, PropBaker, PlaceholderArt + PlaceholderSpec,
PropArtPostprocessor, PropCategoryDefaults, LevelPreviewRenderer, inspectors). Prop prefabs `Assets/Prefabs/Props`,
art `Assets/Art/Props`. Tests `Assets/Tests/EditMode/Levels`, `Assets/Tests/PlayMode/Levels`.
