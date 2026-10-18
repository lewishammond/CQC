# Repository Guidelines

## Project Structure & Module Organization

This is a Unity `6000.7.0b1` project. Gameplay code is organized under `Assets/Scripts/Game`, with assembly definitions for systems such as Ship, Weapons, Destruction, Loading, ParticleSim, and shared Utils. Editor-only extensions live in adjacent `Editor` folders. Scenes are in `Assets/Scenes`, reusable objects in `Assets/Prefabs`, authored data in `Assets/Data`, visual assets in `Assets/VFX`, `Assets/Materials`, `Assets/Shaders`, and `Assets/Sprites`, and settings in `Assets/Settings` and `ProjectSettings`. Tests are under `Assets/Tests/EditMode` and `Assets/Tests/PlayMode`. The embedded package is `Packages/com.cqc.fair-voronoi-split-screen`.

Keep Unity `.meta` files paired with every moved or added asset. Do not commit generated `Library`, `Temp`, `Logs`, `obj`, or IDE/project files; `.gitignore` already excludes them.

## Build, Test, and Development Commands

Open the repository in Unity `6000.7.0b1` and allow packages to resolve. From a shell with the Unity CLI available:

```text
unity test . --mode EditMode
unity test . --mode PlayMode
unity build . --profile WindowsDev --output-path Build/CQC.exe
```

The test commands run the NUnit-based Unity Test Framework assemblies. The build command uses `Assets/Settings/Build Profiles/WindowsDev.asset`.

## Coding Style & Naming Conventions

Use C# with four-space indentation, same-line braces, and focused methods. Follow existing conventions: PascalCase for types, methods, and public members; camelCase for locals and parameters; interfaces begin with `I`; serialized private fields follow the surrounding file. Place new code in the matching feature folder and assembly definition. No repository-wide formatter or linter is configured.

Player-facing UI (HUD, overlays, announcements, popups, world-space labels, in-match panels) must follow `.claude/skills/cqc-ui-style/SKILL.md`; read it before designing or writing UI code.

## Testing Guidelines

Name tests after the behavior they verify, using the existing `*Tests.cs` pattern. Use EditMode for deterministic jobs, utilities, and pure logic; use PlayMode for scene, lifecycle, physics, and runtime behavior. Run both modes when a change crosses the Editor/runtime boundary.

## Commit & Pull Request Guidelines

Recent commits use short, imperative summaries (for example, `Fix Loading` and `Collision Particles`). Keep commits focused. Pull requests should explain the change, identify affected scenes or assemblies, list validation commands and results, link any related issue, and include screenshots or a short capture for visual/gameplay changes. Call out required scene, package, or ProjectSettings updates.

## Security & Configuration Tips

Do not commit credentials, local machine paths, or generated profiler/build output. Treat changes to `ProjectSettings`, Addressables data, and build profiles as project-wide changes and explain them explicitly in the PR.
