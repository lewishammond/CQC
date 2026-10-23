---
name: cqc-ai
description: >
  Read BEFORE writing, changing or explaining any CQC AI code: Utility AI graphs (.utilityai), Value / Precondition /
  Targets / Utility nodes, brains, actions, difficulty, the AI ship pilot (behaviours, perception filters,
  translators, humanisers), AI sensing/perception/awareness, target selection, or bots in general. Maps the two
  layers, how data flows between them, where new code goes, and the rules every extension must follow.
---

# CQC AI system

Two layers. The **Utility AI** decides *what* to do; the **Ship pilot** turns that decision into stick input that
feels human. Full docs: `Assets/Scripts/Game/AI/Utility/README.md` and `Assets/Scripts/Game/AI/Ship/README.md`
(read the relevant one before non-trivial work; this file is the map, not a replacement).

The user writes concrete implementations; Claude builds framework/extension points and says where the user's code goes.

## Layer 1: Utility AI (`AI/Utility`, asmdef `CQC.Game.AI.Utility`)

- `UtilityAgent` (MonoBehaviour) runs a compiled `.utilityai` graph. Brains tick in **`Update`**, each on its own
  interval with a random phase offset. Several brains (Movement, Aim, Shoot…) run side by side; siblings see each
  other's *previous* decision.
- Node kinds: **Value** (`IUtilityValueProvider`, raw number → curve → 0..1), **Precondition** (`IPrecondition`, yes/no
  gate on Requires), **Targets** (`IUtilityTargetSource`, fills a list for For Each), **Operation** (Min/Max/Mean),
  **Utility** (multiplies inputs × Weight; optional subclass for `CanRun`/`Combine`), **Brain** (`UtilityBrainId`).
- Per-target nodes derive from `TargetValue<T>` / `TargetPrecondition<T>` (both `IReadsTarget`); they read
  `brain.Target`, which is the target being scored under For Each, else the current winner's target.
- Node classes: `[Serializable]`, parameterless ctor, attribute (`[UtilityValueProvider("Path", "tooltip", Unit, Min, Max)]`,
  `[UtilityPrecondition]`, `[UtilityTargetSource]`, `[Utility]`). Fields become ports. `UtilityNodeGenerator` writes
  the graph node wrappers after recompile. Renaming/moving a class breaks existing nodes.
- Access the world from a node via `brain.Agent.Owner` and `brain.Agent.GetCachedComponent<T>()` (cached; nulls stored).
- Output of a brain is a `BrainDecision` (`Action` = `UtilityActionId` asset, `Target`). Difficulty via By Difficulty
  nodes (graph compiled per difficulty) and `UtilityDifficulty` assets.
- Debugger: `CQC_DEBUG_AI_DECISIONS` define, `Window > CQC > AI > Utility AI Debugger`.

## Layer 2: Ship pilot (`AI/Ship`, asmdef `CQC.Game.AI.Ship`)

Per fixed step, per AI ship (`AIShipPilot.FixedUpdate` → `ShipPilot`):

```
Brain decisions → Perception filters → Behaviours (Move → Facing → Trigger) → Translator → Humanisers → ShipControls
```

- Ship behaviours **are** `UtilityActionId`s: pick them on a Utility node's Action port. The winning decision's
  For Each target becomes `ctx.Target` (an `IPerceivedTarget`) for that channel (`ShipChannel` Move/Facing/Trigger).
- `ShipPilotProfile` binds brain → channel, plus translator, filter list and humaniser list.
- `ShipPilotContext` (`ctx`) = everything a stage may read: `Self` (truth), `Target.Perceived`, `Kinematics`,
  `Armament` (nullable), `Difficulty`, `Random` (`PilotRandom`), `Time`, `Intent`, `Decision`, `Channel`.
- `ShipSnapshot`: Position, Velocity, HeadingDegrees (0 = +Y), AngularVelocity, Time, IsValid. Movement plane is
  **XY, 2D**. `ITrackable` (in `CQC.Game.Ship`, implemented by `ShipMovement`) is the live source.
- `IShipPilotView` (`AIShipPilot.Pilot`) is the read-only "what the AI believes" view for graph Values and debug.
  `TryPerceive(obj)` returns the filtered snapshot only for channel targets; anything else gets the **truth**.

### "Perception" means two different things here

1. **Perception filters** (`ShipPerceptionFilter<TState>`, exists): distort the *already chosen* target (reaction
   delay, noise, late noticing). They run after the decision, per channel.
2. **Sensing / awareness** (what the AI knows exists, *before* deciding): **no framework yet.** Targets nodes today
   would have to read the world directly. If building it: a per-agent component (sensor ticks on its own interval,
   keeps a contact list with last-seen snapshot + memory/forget time, no per-tick allocation), graph nodes that read
   it via `GetCachedComponent`, sensors as interface/ScriptableObject extension points. Keep it separate from
   perception filters.

## Where code goes

| Thing | Folder (asmdef `CQC.Game.AI.Ship.Implementations` unless noted) | Base |
|---|---|---|
| Move / Facing / Trigger behaviour | `Implementations/Behaviours/{Move,Facing,Trigger}/` | `ShipMoveBehaviour<T>` etc. |
| Translator | `Implementations/Translators/` | `ShipIntentTranslator<T>` |
| Humaniser | `Implementations/Humanisers/` | `ShipHumaniser<T>` |
| Perception filter | `Implementations/Perception/` | `ShipPerceptionFilter<T>` |
| Ship graph Values | `Implementations/Values/` | `ShipValueProvider` / `ShipTargetValue` |
| Generic graph nodes | anywhere referencing `CQC.Game.AI.Utility` | interfaces above |
| Framework changes | `AI/Ship/`, `AI/Utility/` | — |

## Rules

- Assets (behaviours, filters, humanisers, translators) are **shared by every AI ship**: serialized fields = tuning
  only; runtime state lives in `TState` (one per ship, reset in `Enter` / `OnTargetChanged`). `NoState` when none.
- Use `ctx.Random`, never `UnityEngine.Random`.
- No allocation in `GetValue` / `IsMet` / `CanRun` / `GetTargets` / `Tick`. Allocate in constructors.
- Values return **raw units**; the node's curve normalises. Scores must be 0..1 (asserted).
- Need ship data not exposed? Add a getter to `ITrackable` / `IShipKinematics` / `IShipArmament`, don't reach into
  ship internals.
- Tests: `Assets/Tests/{EditMode,PlayMode}/AI/Ship/` and the Utility test folders.
- Prefer interfaces + implementations over wrapper classes; update this skill when the AI architecture changes.
