# CLAUDE.md

Guidance for Claude Code when working in this repository. See also `AGENTS.md` (repository guidelines: structure, build/test commands, style, commit/PR rules) — those rules apply here too.

## Project

CQC is a **top-down space game** built in Unity `6000.7.0b1` (URP, Input System, Addressables, Cinemachine, Platform Toolkit/Steam). It supports local multiplayer with fair Voronoi split-screen (embedded package `Packages/com.cqc.fair-voronoi-split-screen`). Ships have destructible/fracturing hulls, weapons, and a particle simulation.

## Use Unity Skills

**Always use the relevant Unity skills when working in this repo.** Invoke the matching skill via the Skill tool before writing or changing code in that area, and follow its guidance. Rough mapping:

- MonoBehaviours, lifecycle, coroutines/Awaitable: `unity-scripting`, `unity-lifecycle`, `unity-async-patterns`
- Project/scene/prefab structure: `unity-foundations`, `unity-scene-assets`
- Top-down 2D/3D movement, math, and physics: `unity-2d`, `unity-3d-math`, `unity-physics`, `unity-physics-queries`
- Input and local multiplayer join/devices: `unity-input`, `unity-input-correctness`
- UI, menus, HUD, TMP: **`cqc-ui-style` (read first for any player-facing UI)**, `unity-ui`, `unity-ui-patterns`, `unity:optimize-text-mesh-pro`
- Rendering, shaders, VFX: `unity-graphics`, `unity-lighting-vfx`
- Cameras/split-screen: `unity-cinemachine`
- Levels, level props, asteroid fields, markers, map previews: **`cqc-level-editor`** (use `LevelEditorApi`)
- Architecture, data, state: `unity-game-architecture`, `unity-data-driven`, `unity-state-machines`, `unity-game-loop`
- Editor tooling: `unity-editor-tools`
- Tests: `unity-testing`
- Performance: `unity-performance`
- Builds/Addressables/platforms: `unity-platforms`, `unity:unity-cli`, `unity:unity-package-management`
- Audio: **`cqc-audio` (read first for any sound work)**, `unity-audio`, `unity:optimize-audio`
- Bot simulation / balance / map / fun evaluation, bots-only runs: **`cqc-sim-harness`** (dev-only, `CQC_SIM_HARNESS`)
- Player settings, settings menu, GameSettings: **`cqc-settings`** (read first)

## Layout

- `Assets/Scripts/Game/<Feature>` — gameplay systems (Arena, Audio, Destruction, Fracture, GameModes, Loading, Maps, ParticleSim, Physics, Player, Ship, ShipDefinition, ShipSpawner, Simulation, Splitscreen, UI, Utils, Weapons). Each feature has its own `.asmdef`; editor-only code goes in an adjacent `Editor` folder.
- `Assets/Scripts/Menu` — menu code (e.g. PlayerJoin, incl. Platform Toolkit synchronizer).
- `Assets/Scripts/Settings`, `Assets/Scripts/Editor` — settings and shared editor tooling.
- `Assets/Tests/EditMode`, `Assets/Tests/PlayMode` — NUnit tests.
- `Assets/Scenes`, `Prefabs`, `Data`, `VFX`, `Materials`, `Shaders`, `Sprites`, `Settings` — content.
- `Assets/3rdParty` — vendored assets (Shapes, etc.); avoid editing.

## Working rules

- Player-facing UI must follow the `cqc-ui-style` skill (`.claude/skills/cqc-ui-style/SKILL.md`); load it before designing or writing UI code.
- Place new code in the matching feature folder and assembly definition; add asmdef references rather than moving code across assemblies. Watch for circular asmdef references.
- Always keep `.meta` files paired with added/moved/deleted assets. Never hand-edit scene/prefab YAML unless necessary; prefer Unity-side edits.
- Never commit `Library`, `Temp`, `Logs`, `obj`, generated `*.csproj`/`.sln`.
- Treat `ProjectSettings`, Addressables data, and build profiles as project-wide changes and call them out explicitly.
- The working tree often contains unrelated uncommitted changes (scenes, prefabs, generated glyphs). Do not revert or stage files you did not change.
- Top-down game: mind the movement plane and axis conventions (check the surrounding Ship/Physics code before assuming XY vs XZ, and whether 2D or 3D physics is used).
- Code must ALWAYS compile with zero warnings from new or modified code (including analyzer warnings such as UAL0010/UAL0013 — add `[AutoStaticsCleanup]`/`[NoAutoStaticsCleanup]` to types with statics). Check the console after every compile and fix warnings before moving on.
- Avoid per-frame allocations in gameplay code; use the existing `Utils.ObjectPool` for frequently spawned objects.
- Follow C# style from `AGENTS.md`: four-space indent, same-line braces, PascalCase public members, camelCase locals, `I` prefix for interfaces.

## Testing

- EditMode for pure logic/jobs/utilities; PlayMode for scene, lifecycle, physics, runtime behavior. Run both when a change crosses the Editor/runtime boundary.
- Name tests after the behavior verified, using the `*Tests.cs` pattern.

```text
unity test . --mode EditMode
unity test . --mode PlayMode
unity build . --profile WindowsDev --output-path Build/CQC.exe
```
