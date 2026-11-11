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

- Namespaces mirror folders under `AI/Utility` (namespace `CQC.Game.AI.Utility.<Folder>`): `Nodes`, `Scoring`, `Definitions`,
  `Runtime`, `Attributes`, `Curves`, `Difficulty` (own asmdef `CQC.Game.AI.Utility.Difficulty`). `Utility` and `GenericUtility` sit in the
  root namespace/folder (a `Utility.Nodes` namespace would clash with the `Utility` class). Editor code is `...Editor.<Folder>`
  (`Authoring`, `Inspectors`, `Nodes`, `Curves`, `Generator`, `Generated`). Don't name a namespace `Graph` (clashes with `Unity.GraphToolkit.Editor.Graph`).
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
- Utility nodes have a **Fold Inputs** option (inspector / right-click) that hides the nodes wired into them
  (`InputFolding` = which nodes; `UtilityAIGraphFoldView` = hides views via Graph Toolkit internals by reflection).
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
2. **Sensing / awareness** (what the AI knows exists, *before* deciding), in `AI/Ship/Perception/`:
   - `ShipPerception` (MonoBehaviour, `IShipContactSource`) on the **same GameObject as `UtilityAgent`**. On a
     `ByDifficulty` interval it checks every ship in `ShipRegistry` (static list of enabled `ShipMovement`s, in
     `CQC.Game.Ship`) with its sensors, keeps a `List<ShipContact>` (Source, Trackable, cached `PhysicsBody`, LastSeen
     snapshot, IsVisible, First/LastSeenTime) and forgets contacts after a `ByDifficulty` memory time.
   - `ShipSensor` (ScriptableObject): `CanSee(in ShipSensorQuery)`; seen if **any** sensor sees it, so one sensor =
     one complete sense. Helpers: `HasLineOfSight`; raycast/body lookup live in `CQC.Game.Physics.PhysicsUtils`.
     Concrete sensors (`ViewConeSensor`, `ProximitySensor`) in `Implementations/Perception/`.
   - Graph nodes in `Implementations/Perception/`: Has Contact, Known Contacts (Targets), Target Visible,
     Seconds Since Seen.
   - Pilot: `AIShipPilot` passes the `IShipContactSource` to `ShipPilot`; targets are live while visible, frozen at
     `LastSeen` while remembered, invalid (filters skipped) when unknown; live truth when there is no contact source.
   - `ByDifficulty<T>` (`AI/Utility`) = Default + per-difficulty overrides for asset/component tuning.
   - `TransformTrackable` (`CQC.Game.Ship`) makes non-ship test objects trackable; ships use `ShipMovement`.
   - Test rig: "AI Perception Test Cube" in `TestLevel` with `Graphs/ShipCore.utilityai` and `Assets/Data/AI/Sensors/`.
   - **Bearings** (off-screen arrows): `ShipPerception.Bearings` (`ShipBearing`: misjudged unit Direction + coarse
     Strength, no position) for every unseen ship, only while no enemy is visible; tuning `ShipBearingSettings`
     (`ShipBearings` = pure maths). Separate from contacts: never a target. Used by `Has Bearing` / `Bearing Strength`
     nodes and the `FollowBearing` Move (beats Wander, so bots head for the fight instead of roaming).
   - `ShipThreatMemory` (same GameObject as `UtilityAgent`): fading recent damage per attacker (from
     `ShipDamage.Instigator`) + cached `IShipArmament`/`ShipHealth` of other ships (`ShipThreatMemory.Find<T>` falls back
     to GetComponent), plus the cached `OwnBody`.

### Shooting (implemented)

- Gameplay: bullets deal damage (`BulletWeaponProfile.Damage` × `damageOverLifetime` curve); `ImpactInfo`/`ShipDamage`
  carry `Damage` + `Instigator`; own bullets can hit the shooter after clearing the hull. Optional splash
  (`AreaDamageData`, radius 0 = off; `AreaDamage.Apply` on any bullet contact, `ImpactSource.Explosion`). Energy charge
  (`EnergyData`/`Energy`); shot spacing timer runs even with the trigger up. `LiveProjectiles` (static,
  `IProjectileInfo`) lists shots in flight. `IShipArmament` exposes damage after flight time, splash, charge, interval,
  seconds until ready, `PrimaryReady`.
- AI: `ShotAssessment` (HitChance, SelfHitRisk, IncomingDamage, PlannedVelocity). Trigger behaviours `FireAtTarget`
  (per-step self-hit veto scaled by health) and `HoldFire`. `ShootBrain`: Fire: at threat / Fire: return fire / Hold
  fire. Threat = Max(Damage From Target, Target Shots Incoming, Target Aim On Us, Distance In Weapon Range), wired into
  every target-scored Movement/Facing utility; `Is Channel Target` gives stickiness. Health-scaled self-damage concern
  = `Max(Self Hit Risk falling, Own Health rising)` in the graph.

### Movement harness (implemented)

- Facing (and aim) is a **separate brain**; movement code never implements facing. Profiles take a **list** of translators: `ArriveTranslator` writes the move stick only, `AimTranslator` the aim stick (turn-lag lead, tolerance hold) and trigger (only within `MaxAimError`, plus spray at low skill).
- 11 Move behaviours, Move-stick humanisers (`StickLatency`, `StickSpring`, `StickWander`, `SloppyThrottle`), `ReactionDelay` filter. Assets in `Assets/Data/AI/{Pilot,Humanisers,Perception}`.
- Skill: `UtilityDifficulty.Skill` → `ctx.Skill` (override: `ShipPilot.SkillOverride`). Scale error with a `ResponseCurve` over skill (`SkillCurve.Falling()`), never per-difficulty branches.
- Facing (implemented): `FaceTargetLead` (barrel on the real firing solution: `TargetPrediction.FiringSolution` uses `IShipArmament` muzzle position/speed/lifetime + inherited shooter velocity; lead misjudged at low skill) and `FaceTravelDirection`. `FacingBrain` in `Graphs/ShipCore.utilityai` picks them via the `Move Stance Is` precondition. Every Move asset has a `MoveStance` (Attack/Evade/Travel), plus `Move Urgency`, `Turn Needed` and `Distance In Weapon Range`. Aim humanisers: `AimLatency`, `AimOvershoot`, `AimWander`.
- Graph authoring from code: `IPort.GetNode()` is an extension in `Unity.GraphToolkit.Editor.INodeExtensions`; in `unity command eval` (no usings) call it statically and fully qualify every type.
- Graph authoring from code (Editor eval): `GraphDatabase.LoadGraph<UtilityAIGraph>(path)`, `graph.AddNode(new GeneratedNode())`, `node.Position`, `graph.Connect(out, in)`, `port.TrySetValue<T>(v)` (**pass the type explicitly for bools**; boxed `object` bools fail), `ValueNode.SetCurve`, `GraphDatabase.SaveGraph`, then reimport.
- Reuse helpers before writing maths: `ShipTargetMoveBehaviour<T>` (target-only Move base), `Steering`, `TargetPrediction`, `WallProbe`, `TimedHistory<T>`.
- `IShipDecisionSource` on the AI ship overrides brains per channel; `ShipPilot.IgnoreSensors` = pilot sees truth.
- Preview: `Assets/Scenes/Devs/AIBehaviourPreview.unity` (runtime code in `AI/Ship/Preview`, asmdef `CQC.Game.AI.Ship.Preview`, dev-only). Shapes immediate-mode instancing drops multi-line batches here; the preview drawer turns it off while drawing.
- Spring-style humanisers: integrate implicitly (explicit Euler blows up when ω·dt ≈ 1).

- Dash: `DodgeTranslator` (last in the profile's translator list) sets `ShipControls.Dash`/`DashSide` to sidestep the
  soonest shot predicted to hit, gated by `IShipKinematics.CanAffordDash` (dash spends the shared ship Energy pool
  that shots use) and a skill-scaled chance/retry time. `AIShipPilot` turns it into a one-frame press.

### Mode layers, bots, navigation (implemented)

- Core brain `Assets/Data/AI/Graphs/ShipCore.utilityai`; per-mode layers `Graphs/Modes/<Mode>.utilityai` set on
  `GameModeDescription.botBrainLayer`, merged by `UtilityGraphLayering` (`UtilityAgent.SetGraphs`). Layer Brain nodes
  merge by id: **Layer Merge** Add (default) / Replace; core brain settings win.
- Bots: `ShipBotPilotInstaller` (asmdef `CQC.Game.AI.Bots`, a `BotPilotInstallerAsset` from MatchSpawning) on each mode
  implementation's `botPilotInstaller`; `BotRequest.BrainLayer` carries the mode layer.
- Mode knowledge: asmdef `CQC.Game.AI.Ship.Modes` (`MatchState`, `MatchUrgencySource` → `ctx.Boldness`, `CtfIntel`,
  `FlagObjective : IPublicTrackable`, nodes under Modes/CTF and Modes/Match). New modes add a folder here + a layer graph.
- King of the Hill (`Modes/Koth/`): `HillIntel` (current/live/pending hill, In Hill, Held By Me/Other, Contested,
  Life Left; reads `CQC.Game.Props.Hill.HillZone`), `HillObjective : IPublicTrackable`, preconditions (In Hill, Hill
  Contested, Hill Held By Me / By Other, Hill Live, Hill Pending, Hills In Play), values (Distance To Hill, Hostiles In
  Hill, Hill Life Left), targets (Current Hill with a Phase filter, Hostiles In Hill with a Margin), `HoldHill` Move
  (orbit ~0.6×radius, weave, swing to the nearest intruder) and `ClearHill` Move (fight the intruder from inside the
  ring). Both keep their move point inside the hill via `HillGeometry` (pure maths: `ClampInside`, `WillDriftOut`,
  `KeepInside` = clamp to a share of the radius, turn back across the centre when momentum would carry the ship out;
  tests `HillGeometryTests`). Actions `GoToHill` (GoToObjective, no pass-through), `HoldHill`, `ClearHill`.
  Layer `Graphs/Modes/KingOfTheHill.utilityai` (Movement brain, Add): Go to hill 1.6 (Distance To Target curve 1 within
  15 m of the centre, ~0.5 far out), Hold hill 1.8 (Hostiles In Hill curve 1..0.9), Clear hill 1.9, Intercept attacker
  2 (teams, nearest teammate only), all × Match Urgency (0.85..1). **Objective-first rule:** in or near a hill these
  must beat every core Movement option (core weights reach ~1.4, ×1.1 Momentum, and core options have Commit Times of
  2–3 s, so one win = seconds off the hill); only Avoid Walls (weight 3, emergency) may still interrupt. One shared
  **Own Health** node (curve (0,0.3)(0.25,1)(1,1)) feeds Go to hill, Hold hill and Clear hill, so a nearly dead
  holder drops below Flee and leaves instead of dying in the ring (the node was hand-added to the YAML; see
  "Hand-editing graph YAML" below). **Staging:** `KOTH: Stage outside` (weight 2.2, Commit 1.5 s, × Own Health) runs
  `StageAtHill` (wait on a ring 9 m outside the edge, nearest point on our side) with Current Hill (Live Only) when
  `Stage Outside Hill` passes (we're outside and the hill already holds 2 of our side or ≥2 rivals; pure rule
  `HillGeometry.ShouldStage`), so not everyone dives into a crowded/contested hill and Teams never sends the whole team.
  `MatchState.ScoreLimit` includes `HoldLimitRule`.
- Power-ups: nodes in `Implementations/PowerUps/` (asmdef `CQC.Game.AI.Ship.PowerUps`): Ready Power-Ups (Targets),
  Power-Up Desire (per target), rules in `PowerUpAdvisor`; core Movement option **Grab power-up** (1.3, Cooldown 6 s).
  See `cqc-power-ups`.
- Generated node wrappers (`Editor/Generated/UtilityGeneratedNodes.cs`) can be hand-added when the Editor can't
  regenerate (same shape as the generator's output); a later regen rewrites the file identically.
- Navigation: `AI/Ship/Navigation` (`NavWorld` jobs: clearance grid, A*, batched hull probes; `ShipNavigator` in
  `ShipPilot` after the Move channel; settings on `ShipPilotProfile.Navigation`). `MoveIntent.SpeedLimit`,
  `BrakeDistance`, `Direct`. Physics-reading jobs only between `ScheduleReads` and `BeforeSimulate`.
  Wall Distance (Along Travel) / `WallProbe.ClearAlongTravel` ignore ship bodies (`ShipRegistry.IsShipBody`): ships
  aren't walls, so Avoid Walls doesn't fire in crowds; drifting dynamic rocks still count. Nearest mode is unchanged.
  Along Travel readings are held for `WallReadingHold.HoldSeconds` (0.5 s, per agent): escaping turns the velocity so
  the cast misses next tick, and a utility's Commit Time lets go when its score hits 0, so without the hold Avoid Walls
  flickered for one tick at a time (pattern: velocity-based sensors that the chosen action itself clears need a hold).
  Grid cells are Free/Hard/Soft (`NavCell`); small fixed rocks (`NavObstacles.IsSmall`, `smallObstacleRadius`) are Soft:
  paths may cross them (`softCost`, flagged in `NavPathRequest.SoftLegs`) at `ShipNavigator.ToleratedImpactSpeed`
  (from `ShipHealth.ImpactSpeedForDamage` × health-scaled `acceptableHitShare`). Full A\* (real expansions only), goal
  snapping, bare-hull fallback, stuck recovery. Wall Distance defaults to Along Travel (velocity cast, ignores small
  rocks) so Avoid Walls doesn't keep bots out of asteroid fields. Planner tests: `NavPlanningTests` via `NavPlanning.Plan`.
- Hand-editing graph YAML (when the Editor can't be driven): a node = `UserNodeModelImp` block (`m_Guid` + `m_HashGuid`,
  Hash = Value0 then Value1 as little-endian hex, `m_InputConstantsById` → constant rids) + the node-class block +
  its constants (`ResponseCurveSlot` → `PointsResponseCurve` rid); a wire = `WireModel` with From/To node guid + hash and
  port `m_UniqueId`. Register each in `m_GraphNodeModels` / `m_GraphWireModels` and add an `m_GraphElementMetaData`
  entry (Category 0 = node, 2 = wire, Index = position in its list). One Value node may feed several utilities.
  Changing constants (weights, curve keys) needs only the value edit.
- Statics with `[AutoStaticsCleanup]` must be `partial` (the generator adds a partial).

## Where code goes

| Thing | Folder (asmdef `CQC.Game.AI.Ship.Implementations` unless noted) | Base |
|---|---|---|
| Move / Facing / Trigger behaviour | `Implementations/Behaviours/{Move,Facing,Trigger}/` | `ShipMoveBehaviour<T>` / `ShipTargetMoveBehaviour<T>` etc. |
| Shared steering helpers | `Implementations/Common/` | static classes / `TimedHistory<T>` |
| Translator | `Implementations/Translators/` | `ShipIntentTranslator<T>` |
| Humaniser | `Implementations/Humanisers/` | `ShipHumaniser<T>` |
| Perception filter | `Implementations/Perception/` | `ShipPerceptionFilter<T>` |
| Ship graph Values | `Implementations/Values/` | `ShipValueProvider` / `ShipTargetValue` |
| Perception nodes | `Implementations/Perception/{Values,Preconditions,Targets,Sensors}/` | — |
| Generic graph nodes | anywhere referencing `CQC.Game.AI.Utility` | interfaces above |
| Framework changes | `AI/Ship/`, `AI/Utility/` | — |

New scripts: **Assets > Create > CQC > Custom Scripts > AI > {Graph (incl. Ship Value / Ship Target Value), Pilot (behaviours, translator, humaniser, filter, sensor)}** (templates in `Assets/ScriptTemplates`; Unity reads them only at
startup, so restart the Editor after editing one).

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
