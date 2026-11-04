# AI ship pilots

Turns Utility AI decisions into ship controls that feel human. This folder is the **framework**. Your concrete behaviours go in `Implementations/`, and you don't edit anything else to add them.

## Pipeline (every fixed step, per AI ship)

```
Brain decisions ─► Perception filters ─► Behaviours ─────────► Translator ──────► Humanisers ───────► ShipControls ─► ShipController / ShipShooting
(UtilityAgent)     (target: late,         Move → Facing →       (intent → sticks)   (wander, slew,       (same sticks + trigger a player has)
                    noisy)                Trigger: ShipIntent                       trigger hesitation)
```

`AIShipPilot` (component) feeds brain decisions into `ShipPilot` (plain C#), which runs the stages. While enabled, the pilot replaces the ship's `ShipInput` as the control source.

### How it fits together

```mermaid
flowchart TD
    subgraph Decide["1 · Decide what (Utility AI, Update)"]
        Sensors["ShipPerception + ShipSensors<br/>(what ships we know about)"]
        Brains["UtilityAgent brains<br/>Movement · Facing · Trigger"]
        Source["IShipDecisionSource (optional)<br/>e.g. preview director"]
        Sensors -->|Known Contacts| Brains
    end

    subgraph Pilot["2 · Fly it (ShipPilot, every FixedUpdate)"]
        Decision["Per channel: BrainDecision<br/>= behaviour asset + target"]
        Filters["Perception filters<br/>ReactionDelay…<br/>(target seen late / noisy)"]
        Behaviours["Behaviours<br/>Move → Facing → Trigger<br/>write ShipIntent"]
        Translator["Translators<br/>ArriveTranslator (move) → AimTranslator (aim, trigger)<br/>(intent → clean sticks)"]
        Humanisers["Humanisers<br/>StickLatency → StickSpring → StickWander → SloppyThrottle →<br/>AimLatency → AimOvershoot → AimWander"]
        Decision --> Filters --> Behaviours --> Translator --> Humanisers
    end

    Brains -->|winning action + For Each target| Decision
    Source -.->|overrides a channel| Decision
    Sensors -.->|visible / last seen / unknown| Filters

    Skill["UtilityDifficulty.Skill<br/>(Easy 0.2 · Normal 0.55 · Hard 0.9)<br/>→ ctx.Skill"]
    Skill -.->|ResponseCurve over skill| Filters
    Skill -.->|ResponseCurve over skill| Humanisers

    Helpers["Shared helpers<br/>ShipTargetMoveBehaviour · Steering ·<br/>TargetPrediction · WallProbe · TimedHistory"]
    Helpers -.-> Behaviours

    Humanisers -->|ShipControls<br/>same sticks as a player| Ship["ShipController / ShipShooting<br/>→ flight model"]
```

- **Decide** runs in `Update` on each brain's own interval; **Fly** runs every fixed step, so a decision lasts until the brain changes its mind.
- Each channel's target is what the AI **perceives**: live while the sensors see it, frozen at the last sighting while remembered, unknown after that. Filters then make that view late or noisy.
- Behaviours only say *where* (`GoTo` / `Fly`); the translators decide *how hard to push*; humanisers make the push human. Skill mostly reaches the last two stages, so a behaviour plays the same at every difficulty and only the execution gets sloppier. (The one exception is lead judgement in `FaceTargetLead`: misjudging lead is a decision error, not a stick error.)
- Facing and Trigger are separate brains. A profile runs a **list** of translators in order on the same controls, each owning its part: `ArriveTranslator` the move stick, `AimTranslator` the aim stick and trigger.

## Assemblies

| Assembly | Folder | What |
|---|---|---|
| `CQC.Game.AI.Ship` | `AI/Ship/` | Framework: base classes, pipeline, `AIShipPilot`, `ShipPilotProfile`. Don't add behaviours here. |
| `CQC.Game.AI.Ship.Implementations` | `AI/Ship/Implementations/` | **Your code.** Already references the framework, Utility AI, Curves, Ship and Unity.Mathematics. |
| `CQC.Game.AI.Ship.Editor` | `AI/Ship/Editor/` | Scene gizmos for a selected pilot. |
| `CQC.Game.AI.Ship.Tests` / `.PlayModeTests` | `Assets/Tests/{EditMode,PlayMode}/AI/Ship/` | Framework tests. |

Ship-side seams live in `CQC.Game.Ship`: `ShipControls`, `IShipControlSource`, `ITrackable`, `IShipKinematics` and `IShipArmament`.

## Where you write implementation code

| You want… | Put it in | Derive from | Override |
|---|---|---|---|
| Where to fly (chase behind a target, strafe orbit, flee…) | `Implementations/Behaviours/Move/` | `ShipMoveBehaviour<TState>` | `Tick(in ShipPilotContext ctx, TState s, ref MoveIntent move)`: call `move.GoTo(point, urgency, arriveRadius)` or `move.Fly(velocity)` |
| Where to point (face target, face heading…) | `Implementations/Behaviours/Facing/` | `ShipFacingBehaviour<TState>` | `Tick(…, ref FacingIntent facing)`: call `facing.LookAt(point)` or `facing.Face(direction)`. `ctx.Intent.Move` is this tick's move intent. |
| When to shoot | `Implementations/Behaviours/Trigger/` | `ShipTriggerBehaviour<TState>` | `Tick(…, ref TriggerIntent trigger)`: call `trigger.Fire(maxAimError)` or `trigger.Hold()` |
| Intent → sticks (arrival, braking, aiming) | `Implementations/Translators/` | `ShipIntentTranslator<TState>` | `Translate(in ctx, TState s, ref ShipControls controls)`: write your part (`controls.Move`, or `controls.Aim` / `controls.PrimaryFire`) from `ctx.Intent`, leaving the rest to the profile's other translators |
| Human feel (aim wander, overshoot, sloppy sticks, trigger discipline) | `Implementations/Humanisers/` | `ShipHumaniser<TState>` | `Apply(in ctx, TState s, in ShipControls translated, ref ShipControls controls)` |
| Reaction delay, late noticing | `Implementations/Perception/` | `ShipPerceptionFilter<TState>` | `Perceive(in ctx, TState s, in ShipSnapshot truth, ref ShipSnapshot perceived)`; optional `OnTargetChanged` |
| Graph inputs (distance to target, angle off nose…) | `Implementations/Values/` | `ShipValueProvider` / `ShipTargetValue` | `GetValue(brain, pilot)` / `GetValue(brain, pilot, in target)`; mark `[Serializable, UtilityValueProvider("Ship/…")]` |

Behaviours also have optional `Enter`/`Exit` overrides, called when the behaviour starts (it won, or its target changed) and when it stops.

A Move behaviour that needs a target can derive from `ShipTargetMoveBehaviour<TState>` instead: it skips the tick while the target is unknown and hands you the perceived target as `in ShipSnapshot target`.

### Shared helpers (`Implementations/Common/`)

Use these instead of re-deriving the maths in each behaviour:

| Helper | For |
|---|---|
| `ShotAssessment` | Trigger maths: `HitChance` (how close a shot fired now passes, how far the target could dodge, walls in the way, splash), `SelfHitRisk` (flying into our own bullet as our ship eases to its planned velocity, or splash bursting near us), `IncomingDamage` (live shots on course to hit us, via `LiveProjectiles`), `PlannedVelocity` (velocity a `MoveIntent` asks for), `ClosestApproach`. |
| `Steering` | Rotate, `SideOf` (signed amount left/right), left perpendicular, safe direction, orbit point, `IsZero` / `ZeroLength`. Degrees, 0 = +Y, CCW positive. |
| `TargetPrediction` | Where a target will be, intercept point, angle off its nose, gun-arc check, tail point, `SideSign` (+1/-1). `FiringSolution`: which way to fire so a shot hits, using the weapon's real facts (muzzle position, muzzle speed, lifetime, shots inheriting our velocity; bullets fly straight, with no damping or gravity). `NoseForFireDirection`: allows for a barrel that isn't on the nose. |
| `WallProbe` | Raycast feelers: clear distance, clearest escape direction, push away from walls, nearest wall. Look up `FindOwnBody` once in `Enter`. |
| `TimedHistory<T>` | Fixed-size "what was it N seconds ago" buffer (reaction delay, latency). No per-tick allocation. |
| `SkillCurve` | `Falling()`: default `ResponseCurve` for "how sloppy at this skill" (1 at skill 0, 0 at skill 1). `IsOff(amount)`: skip the stage when the error is negligible. |
| `IShipKinematics.ThrustEfficiency` | How much of top speed a thrust direction gets for a given nose; the same rule the flight model uses. |

## Difficulty and skill

`UtilityDifficulty.Skill` (0 = clumsy, 1 = flawless; Easy 0.2 / Normal 0.55 / Hard 0.9) reaches every stage as `ctx.Skill`. Humanisers and filters read a `ResponseCurve` over skill, so a new difficulty asset needs no code. `ShipPilot.SkillOverride` replaces it for tuning tools; `ShipPilot.Skill` is the value in use.

## What's implemented

- **Translators**: `ArriveTranslator` (move stick only): cruise → brake in time to stop at the arrive radius → settle, correcting sideways slide and allowing for strafe/reverse efficiency. `AimTranslator` (aim stick + trigger): aims along the Facing intent; while the wanted direction keeps sweeping round, it aims ahead by the nose's turn lag; inside the facing tolerance it holds the nose still. It pulls the trigger only while the nose is within the Trigger behaviour's `MaxAimError`, widened at low skill (spray).
- **Move behaviours** (all in `Graphs/ShipCore.utilityai`): Chase, Intercept, Hold Range, Strafe, Flank, Flee, Ram, Dodge, Search Last Known, Follow Bearing, Avoid Walls, Wander. `WallDistance` value feeds Avoid Walls. Each Move asset has a **stance** (`MoveStance`: Attack, Evade, Travel) so other brains can react to what movement is for without knowing each behaviour.
- **Facing behaviours**: `FaceTargetLead` (Face Target): points the **barrel** at the firing solution on the Facing target; out of range or unarmed, it points straight at the target. Weaker pilots misjudge lead for a few seconds at a time (`leadErrorBySkill`). `FaceTravelDirection` (Face Travel): points where the Move intent wants to go (move point or wanted velocity), else along the drift.
- **Facing brain** (`FacingBrain` in `Graphs/ShipCore.utilityai`): *Aim: attacking* (stance Attack → Face Target, each visible contact, favouring targets in weapon range); *Aim: covering retreat* (stance Evade, target close and pointing at us → Face Target; weight By Difficulty: Easy 0.6, Default 1.3, Hard 1.6); *Face travel: fast* (not attacking, Move Urgency high); *Face travel: hard turn* (not attacking, Turn Needed high); *Face travel: wander* (stance Travel). The profile's facing fallback is Face Travel.
- **Graph nodes**: `Move Stance Is` (precondition, with Not), `Move Urgency`, `Turn Needed`, `Distance In Weapon Range` (distance ÷ the weapon's real range).
- **Humanisers**: move stick: `StickLatency`, `StickSpring` (lag + overshoot), `StickWander` (unsteady hand), `SloppyThrottle` (all-or-nothing push, favoured directions, attention lapses). Aim stick: `AimLatency` (late onto targets), `AimOvershoot` (big flicks swing past), `AimWander` (shots scatter; steadier when fine-tracking).
- **Trigger behaviours**: `FireAtTarget`: fires on the Trigger target once the barrel is within the target's apparent size plus skill-scaled slack; every step it re-checks `SelfHitRisk` against the current Move intent and holds above a risk limit that tightens as health drops (`riskLimitAtFullHealth` → `riskLimitAtNoHealth`). `HoldFire`: releases the trigger (the profile's trigger fallback). Assets `FireAtTarget`, `ReturnFire` (looser aim) and `HoldFire` in `Assets/Data/AI/Actions/`.
- **Shoot brain** (`ShootBrain` in `Graphs/ShipCore.utilityai`): *Fire: at threat* (each visible contact, requires Weapon Ready; Hit Chance × Shot Damage × Threat × safety × charge × Is Channel Target (Facing)); *Fire: return fire* (weight 0.8; only targets whose shots are incoming, looser Hit Chance); *Hold fire* (weight 0.15 baseline, lets charge recover). Safety = `Max(Self Hit Risk falling, Own Health rising)`: at high health the risk barely matters, near death it decides. Charge = `Max(Weapon Charge, Hit Chance steep)`: low on charge, only near-certain shots.
- **Threat**: one `Max` of Damage From Target, Target Shots Incoming, Target Aim On Us and Distance In Weapon Range (each floored at 0.5 so it ranks targets rather than gating them). It feeds every target-scored Movement and Facing utility and Fire: at threat, so all brains favour the biggest threat; `Is Channel Target` (own channel) adds stickiness. Incoming Fire boosts Dodge Fire.
- **Weapon / threat graph nodes**: `Hit Chance`, `Shot Damage` (share of the target's current health one hit takes, after damage-over-lifetime falloff, resistance and invulnerability), `Weapon Charge`, `Weapon Ready` (precondition: shot spacing passed + charge for a shot), `Self Hit Risk`, `Incoming Fire`, `Target Shots Incoming`, `Target Aim On Us`, `Damage From Target`, `Is Channel Target`.
- **`ShipThreatMemory`** (`Perception/`, framework): on the same GameObject as `UtilityAgent`. Remembers recent damage per attacker (from `ShipHealth.Damaged`'s `Instigator`, fading with a `ByDifficulty` half-life) and caches other ships' `IShipArmament` / `ShipHealth` for threat nodes. Nodes fall back to a direct lookup without it, but Damage From Target then reads 0.
- **Perception filter** `ReactionDelay`: sees the target as it was a moment ago.
- **Bearings** (`ShipBearing`, `ShipPerception.Bearings`, framework): the AI's version of a player's off-screen arrows. While a bot sees **no enemy** (visible hostile contact), each scan gives it a rough direction to every other ship it can't see, plus a coarse **Strength** (1 = near, 0 = far, snapped to `StrengthSteps`). The direction error is smooth Perlin noise centred on zero (`ErrorDegrees`, `DriftSeconds`, both `ByDifficulty`) and shrinks to `NearErrorScale` as the ship gets nearer, so following it always converges. Tuning: `ShipBearingSettings` on `ShipPerception` / `ShipBotPilotInstaller`. A bearing is **not** a contact: never a For Each target, never aimed or fired at. Maths in `ShipBearings` (tests: `ShipBearingTests`). Gizmos draw them as magenta arrows (blue for teammates).
- **`FollowBearing`** (Move, stance Travel, no target): heads `leadDistance` along the strongest hostile bearing, re-picking when it swings by `repickDegrees` or every `repickSeconds`; sticks with one ship unless another feels `switchMargin` nearer. Graph: *Follow Bearing* in the Movement brain (Requires `Has Bearing`, Input `Bearing Strength` 0→0.6, 1→1, weight 0.3), so it always beats *Wander* (0.1) and Wander only runs with no enemy bearing. *Search Last Known* still wins straight after losing sight.
- Assets: `Assets/Data/AI/Pilot/` (profile, translator), `Humanisers/`, `Perception/`.

## Navigation (`AI/Ship/Navigation`)

Runs inside the pilot between the Move behaviour and the translators (`ShipNavigator`, settings on the profile's
**Navigation** block). Behaviours keep calling `GoTo` / `Fly`; navigation makes them get there confidently:

- `NavWorld` builds a **clearance grid** of the arena from static/kinematic shapes (a Burst job reading the physics
  world between `PhysicsStepper2D.ScheduleReads` and `BeforeSimulate`, then a distance-transform job completed the next
  frame). It rebuilds when `ObstacleChanges` fires (pixel destruction, fracture), at most once a second.
- `GoTo` points with no clear straight line get an **A\* path** (Burst job, scheduled in LateUpdate, lands the next
  frame) that blocks lanes narrower than hull + margin and only mildly prefers open space. The ship steers at the next
  waypoint, brakes only for the path's end (`MoveIntent.BrakeDistance`) and slows for corners and tight lanes
  (`MoveIntent.SpeedLimit`).
- Every move is checked by **hull probes**: a fan of circle casts per ship, batched into one job per fixed step and
  read the next step. Dynamic things (ships, loose asteroids, debris) are handled here.
- Margin falls with skill and boldness. `MoveIntent.Direct = true` (Ram, Avoid Walls) skips all of it.
- **Map knowledge / lanes**: A\* searches the whole grid (no early give-up on a long wall), and `laneBias` makes it
  favour wide-open lanes. A goal buried in an obstacle (a target hugging a rock) is snapped to the nearest cell the
  hull fits (`snapRadius`). If the goal is still out of reach it replans with bare-hull clearance before settling for
  the closest point.
- **Small rocks and hits**: fixed bodies whose bounds fit within `smallObstacleRadius` (`NavObstacles.IsSmall`) are
  mapped as *soft* cells (`NavCell.Soft`, `NavGridView.HardClearance` ignores them). While health allows, paths may cross
  them at `softCost` per metre (so a nearby lane still wins), legs through them are flagged (`NavPathRequest.SoftLegs`),
  and the ship slows to `ShipNavigator.ToleratedImpactSpeed`: the impact speed at which one bump costs
  `acceptableHitShare` of its current health (`ShipHealth.ImpactSpeedForDamage`). The share fades to 0 between
  `confidentAboveHealth` and `cautiousBelowHealth`, grows with boldness and shrinks at low skill. Probes steer round
  big things only and just cap speed for small ones.
- **Stuck recovery**: no progress for `stuckSeconds` (not closer to the goal and not moved) → bigger hit share
  (`stuckHitShare`), margin drops to bare hull, immediate replan.
- **Wall Distance** (drives Avoid Walls) defaults to *Along Travel*: one hull cast along the velocity, ignoring small
  rocks, so Avoid Walls is an emergency rather than a reflex that kept ships out of asteroid fields. *Nearest* is the
  old ring-of-rays reading.
- Debug: select an AI ship; the gizmo draws the path (orange legs = through small rocks), a red ring while stuck and
  the brushing speed.

## Game modes (`Implementations/Modes`, asmdef `CQC.Game.AI.Ship.Modes`)

- `MatchState` (clock, score limit, scores; cached per frame) and `MatchUrgencySource` (per bot, 0..1 urgency that
  builds late in the match and when behind). Urgency is the pilot's `ctx.Boldness` (`IShipBoldnessSource`) and the
  graph's **Match Urgency** value.
- CTF: `CtfIntel` (bases, flags, carriers), `FlagObjective` (flags/bases as `IPublicTrackable` targets, known without
  seeing them), Targets/Preconditions/Values under **Modes/CTF**, Move behaviours Escort Carrier, Defend Base, Hold With
  Flag, plus the generic Go To Objective.
- Contacts carry their team; Known Contacts / Has Contact skip teammates unless **Include Teammates**. Fire At Target
  holds when a teammate is in the line of fire and friendly fire is on.
- Bots in real matches get their pilot from `ShipBotPilotInstaller` (`Assets/Data/AI/Bots`), assigned on each mode
  implementation's **Bot Pilot Installer** field.

## Preview scene: `Assets/Scenes/Devs/AIBehaviourPreview.unity`

Open it and press Play. An AI ship and a target ship in a walled arena; the overlay (F1) lets you force any Move behaviour or let the brain decide, switch difficulty or override skill, turn humanisers and filters on/off, pick a target pattern or fly the target yourself (keyboard/gamepad), change time scale, pause (F2), step (F3) and reset (F5). Time controls are their own `PreviewTimeControls` component; `AIPreviewDirector` handles the AI settings. Game-view lines show the move goal, clean vs humanised stick, perceived target and both paths. "Edit" buttons select the asset; edits made in Play Mode are kept.

`IShipDecisionSource` (on the AI ship) is how the preview forces behaviours: when present and returning true, it decides that channel instead of the brain. The preview forces Move only; Facing always comes from the Facing brain, which reacts to the forced Move behaviour's stance. `ShipPilot.IgnoreSensors` lets the pilot see the truth while the brains still use sensors (the view cone follows the nose).

### Rules

- **Keep runtime state in `TState`.** Every asset (behaviour, translator, humaniser, filter) is shared by all AI ships, so serialized fields are tuning only. The pilot creates one `TState` per ship and keeps it, so reset it in `Enter` / `OnTargetChanged`. Use `NoState` when you need none.
- **Use `ctx.Random`**, never `UnityEngine.Random`, so each pilot is different but reproducible from its seed.
- **Don't allocate per tick.** Allocate in `TState`'s constructor.
- **Tune by difficulty** with `ctx.Difficulty`. A `ResponseCurve` field gives you the curve editor for "error vs skill".
- **Read the world the way the AI sees it.** Use `ctx.Target.Perceived` for the target and `ctx.Self` for your own ship (always true). Handling limits are in `ctx.Kinematics`; muzzle speed and fire direction are in `ctx.Armament` (null when the ship is unarmed).
- **Need data that isn't exposed?** Add a getter to `IShipKinematics` / `ITrackable` / `IShipArmament`. Don't reach into ship internals. (`IShipArmament` has the primary weapon's muzzle speed, lifetime, range, fire direction, muzzle position, damage after a flight time (`PrimaryDamageAfter`), splash radius/damage, charge, shot interval, seconds until ready and `PrimaryReady`, read live from the weapon.)

### Skeleton

```csharp
namespace CQC.Game.AI.Ship.Implementations
{
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/My Behaviour")]
    public sealed class MyMoveBehaviour : ShipMoveBehaviour<MyMoveBehaviour.State>
    {
        public sealed class State { /* per-ship runtime values */ }

        [SerializeField] private float someTuning = 1f;

        protected override void Enter(in ShipPilotContext ctx, State s) { /* reset s */ }

        protected override void Tick(in ShipPilotContext ctx, State s, ref MoveIntent move)
        {
            // your code: decide where to fly, then move.GoTo(...) or move.Fly(...)
        }
    }
}
```

## Wiring an AI ship

1. Create a `ShipPilotProfile` (`Create > CQC > AI > Ship Pilot Profile`):
   - Bind one brain per channel, e.g. Movement → Move, Aim → Facing, Shoot → Trigger. Each channel takes an optional fallback behaviour.
   - Set the translators (e.g. Arrive, then Aim), perception filters and humanisers. Lists run in order.
2. Create behaviour assets from your classes and pick them on Utility nodes' **Action** ports, in the brain bound to the behaviour's channel. A utility's For Each target becomes `ctx.Target`.
3. On the ship, add `UtilityAgent` (graph and difficulty), `AIShipPilot` (profile and seed), `ShipPerception` and `ShipThreatMemory` to the same GameObject.
4. Add `AIShipPilot` to `ShipActivation`'s **Controls** so it stops with the ship.

If a channel's winning action isn't a behaviour for that channel, the fallback runs and a warning is logged once.
