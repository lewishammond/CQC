# Utility AI Graph

This is the framework only, with no game AI yet. You author `.utilityai` graphs, and a `UtilityAgent` component evaluates them.

```
[Health    ~curve~]──┐
                     ├──► [Flee]   ──┐
[Enemy Dist ~curve~]─┘               ├──► [Brain: Movement] ──► winner + why
[Has Target]───────────► [Strafe] ───┘
```

There are six node kinds. Values and Preconditions are C# classes you write; the rest are built in. The graph only wires them together.

| Node | Class | Job |
|---|---|---|
| **Value** | `IUtilityValueProvider` + `[UtilityValueProvider("Path")]` | Reads one number from the game (health, distance, speed…). Its **Curve** turns that number into a 0..1 score. With `UseCurve = false` there is no curve and the number itself is the score. |
| **Precondition** | `IPrecondition` + `[UtilityPrecondition("Path")]` | A yes/no gate. Wire it into a utility's **Requires** port. If it fails, that utility scores 0. |
| **Targets** | `IUtilityTargetSource` + `[UtilityTargetSource("Path")]` | Optional. Lists things to choose between, such as every enemy ship. Wire it into a utility's **For Each** port: the utility is scored once per target, and the best target wins along with it. |
| **Operation** | built in: **Min**, **Max**, **Mean** | Merges several Value scores into one. Min = all must be high (AND), Max = any one is enough (OR), Mean = average. Its output is a Value, so it feeds a Utility or another Operation. |
| **Utility** | built in (**Utility**), or your own `Utility` subclass + `[Utility("Path")]` | One option a brain can pick: Flee when hurt, Attack… Type its **Name** on the node (that becomes its title). Wire Values into **Inputs**; their scores are multiplied together, then by **Weight**. Its **Action** says what the agent does when it wins. |
| **Brain** | built in (`UtilityBrainId` asset) | One decision layer (Movement, Shoot…). The highest-scoring utility wired into **Options** wins. |

Use the built-in **Utility** node for almost everything. Write a `Utility` subclass only when you need code: an extra gate (`CanRun`) or your own way of merging inputs (`Combine`). It appears in the node search under **Utilities** and also has a Name.

Each kind has its own colour and icon, and wires take the colour of the node they come from: Value cyan, Precondition gold, per-target Value or Precondition lavender, Targets orange, Operation mint, Utility green, Brain magenta (named after its Brain Id, e.g. "Movement Brain"). Hover a node's header to see its tooltip.

Node subtitles summarise settings at a glance:
- **Value:** the curve's X range, unit and shape, e.g. `0–40 m/s · Linear, falling` or `0–50 m · peak at 25`. `as is` means there is no curve.
- **Utility:** its action, e.g. `→ Flee`, then `each Enemy Ships` when For Each is wired, plus `×0.2` when its Weight isn't 1. `no action` means the Action port is empty.

The graph warns (yellow) about things that are probably mistakes:
- a Utility not wired to any Brain, or a Brain with no utilities,
- a Value, Precondition, Targets or Operation node not wired into anything,
- an Operation with no inputs (it always scores 0); an Operation wired into itself is an error,
- a curve that gives every value the same score, or one that goes outside 0..1,
- a negative Weight, Commit Time or Cooldown, or a Variety outside 0..1,
- a Utility with no Action,
- a Utility that declares `[UtilityUsesInputs(typeof(X))]` but has no X wired in,
- a By Difficulty node not wired into anything, or with an empty or repeated difficulty under Overrides,
- a **per target** Value or Precondition on a Utility with no For Each, or a For Each with no per-target node (every target would score the same).

See `Examples/LayoutExample.utilityai`. Its placeholder nodes compile only with `UTILITY_GRAPH_EXAMPLES` defined. **Shoot** shows For Each: the **Enemies** node makes three placeholder enemies at 10, 25 and 40 m, and Shoot's **Target Distance** curve peaks at 25 m, so the Shoot brain picks Enemy 2. A **By Difficulty** node sets Shoot's Weight: 2 on Hard, 1 for every other difficulty (`Examples/Difficulties` has Easy, Normal and Hard).

## Scoring guide: what number should I output?

**Higher score = more likely to win.** Every Value, curve and `Combine` result must be in **0..1**. Anything outside that raises an assertion in the Editor and development builds and is then clamped. The graph also warns about curves that go above 1 or below 0. **Weight** is the one exception: it can be any value ≥ 0, so a utility's final score can go above 1. In each brain, the highest final score wins. So:

- **"I want this to happen most of the time"**: make it score high in normal situations. Its curves should sit near the top (0.7–1) across the usual range of values.
- **"Only in special cases"**: its curves should be near 0 normally and rise only when the case happens. For example, Flee's Health curve is 0 at full health and 1 near death.
- **"Never while X"**: use a Precondition (Requires), or a curve that drops to 0 at that value. Any input at 0 makes the whole utility 0.
- **"Do this when nothing else wants to"** (idle, hold fire): give it no inputs (it scores 1) and a low **Weight** such as 0.2. It wins only when every other option is below 0.2.
- **"Prefer A over B when both make sense"**: give A a higher **Weight** (e.g. 1.5), or B a lower one (e.g. 0.7).

### Reading a curve

- **X axis**: the Value's raw number, in its own units, e.g. Speed 0..40 m/s.
- **Y axis**: how much that number makes the utility want to win, from 0 (not at all) to 1 (fully).

Shapes that come up a lot:

| You want | Shape | Example |
|---|---|---|
| More X → more wanted | Linear | Ammo → Shoot |
| More X → less wanted | Linear + Flip | Speed 0..40 → Shoot: slow ships shoot more |
| Only around a sweet spot | Bell (Midpoint at the sweet spot) | Enemy Distance peaking at 25 m → Strafe |
| On/off past a threshold | Step, or a steep S-Curve | Health below 0.3 → Flee |
| Barely matters until extreme | Exponential (or Logarithmic + Flip) | Heat → Cool Down |
| Anything else | Custom points | |

Each Value node shows its curve as a small chart. **Click it** to open the curve editor:
- Pick a shape from the row of thumbnails.
- Set **From/To**, the raw values the shape covers. Below From scores as From and above To scores as To.
- Tune **Steepness** and **Midpoint** (only the shapes that use them show them), **Flip**, and **Lowest/Highest score**.
- **Double-click the chart** to copy the current shape into custom points and edit it point by point. The **Custom points** button does the same with fewer points.
- Custom points edit like an AnimationCurve:
  - Drag a point to move it. Click a point to select it, then drag its gold handles to set how steeply the curve passes through it.
  - Double-click to add a point.
  - Right-click a point for **Smooth**, **Flat**, **Linear**, **Broken** (separate slopes on each side) or **Delete**.
  - The selected point's position and slopes can also be typed in below the chart.
- The chart labels X in the Value's own units (e.g. "Speed (m/s)") and Y as Score 0..1. Hover to read off a point. While the debugger watches an agent, a gold marker shows the value it reads right now.

A new node's curve is a rising line over the range its Value class declares (`Min`/`Max`, below), so 0..1 values pass through unchanged by default.

Curves are `IResponseCurve`s: `ShapedResponseCurve` (named shapes) and `PointsResponseCurve` (custom points). Scoring, the graph's checks, the header text and the editor only use the interface, so another kind of curve can be added as a new class. The curves live in their own assemblies under `Curves/`: `CQC.Game.AI.Utility.Curves` holds the curve types and `CQC.Game.AI.Utility.Curves.Editor` holds the chart and editor window. Neither knows about the graph: the window edits through `IResponseCurveHost`, and the graph supplies `ValueNodeCurveHost`.

### Why multiply?

Inputs are multiplied, so one bad input pulls the whole score down. "Attack" with full ammo but no target in range shouldn't score well. Multiplying would normally punish utilities with more inputs, so the framework adds a correction for the number of inputs (the IAUS method). Override `Combine` in your utility class if you want something else (see Utility below).

### Momentum, minimum score and variety (on the Brain)

- **Momentum 0.1**: the current winner gets ×1.1, so a challenger has to be clearly better before the brain switches. This stops jittering between two close options.
- **Minimum Score 0.01**: if nothing reaches it, the brain has no winner (`HasWinner == false`).
- **Variety 0**: always pick the best option. At **0.1**, any option within 10% of the best may be picked at random, so agents don't all act identically. The current winner stays while it is still in that range, so variety doesn't cause flip-flopping.

### Commit Time and Cooldown (on the Utility)

- **Commit Time 2**: once this utility wins, it keeps winning for at least 2 seconds, even if something else scores higher. It only lets go early if its own score drops to 0. Use it for things that look silly when interrupted, like a dodge roll.
- **Cooldown 5**: after this utility stops winning, it can't win again for 5 seconds. Use it for things that shouldn't repeat back to back, like a taunt.

Both are 0 (off) by default. The Utility's subtitle shows them, e.g. `→ Dodge · commit 2s`.

Use the **Utility AI Debugger** to see live scores and why a utility won.

## Adding nodes

After a recompile, `UtilityNodeGenerator` writes the graph node classes into `Editor/Generated/UtilityGeneratedNodes.cs`. You only write the runtime class. Rules for every node class:
- Mark it `[Serializable]` and give it a parameterless constructor.
- Its public or `[SerializeField]` fields become editable ports on the node.
- Don't allocate in `GetValue`, `IsMet` or `CanRun`; they run every tick.
- Renaming or moving a class breaks existing nodes of that type.

### Value

```csharp
[Serializable, UtilityValueProvider("Ship/Speed", "Current speed in m/s.", Unit = "m/s", Min = 0f, Max = 40f)]
public sealed class ShipSpeed : IUtilityValueProvider
{
    public float GetValue(IUtilityBrain brain)
    {
        var body = brain.Agent.GetCachedComponent<Rigidbody2D>();   // cached; no per-tick GetComponent
        return body == null ? 0f : body.linearVelocity.magnitude;   // raw units; the node's curve scores it
    }
}
```

Return the raw number in its own units. Don't normalise it yourself; the curve on the node does that. `Unit` labels the curve's X axis and the node header. `Min`/`Max` is the range a new node's curve covers (default 0..1); each node can change it.

### Precondition

```csharp
[Serializable, UtilityPrecondition("Ship/Has Target")]
public sealed class HasTarget : IPrecondition
{
    public bool IsMet(IUtilityBrain brain) => brain.Agent.GetCachedComponent<ShipTargeting>()?.Target != null;
}
```

### Targets

```csharp
[Serializable, UtilityTargetSource("Ship/Enemy Ships", "Every enemy ship in the arena.")]
public sealed class EnemyShips : IUtilityTargetSource
{
    public void GetTargets(IUtilityBrain brain, List<UnityEngine.Object> targets)
    {
        foreach (ShipHealth ship in ShipRegistry.Enemies(brain.Agent.Owner))   // no allocation
            targets.Add(ship);
    }
}
```

#### Per-target Values and Preconditions

A Value or Precondition that is about **the target** derives from `TargetValue<T>` or `TargetPrecondition<T>`. The target being scored is passed in, already cast to `T`:

```csharp
[Serializable, UtilityValueProvider("Ship/Distance To Target")]
public sealed class DistanceToTarget : TargetValue<ShipHealth>
{
    protected override float GetValue(IUtilityBrain brain, ShipHealth target) =>
        Vector2.Distance(brain.Agent.Owner.transform.position, target.transform.position);
}

[Serializable, UtilityPrecondition("Ship/Target In Sight")]
public sealed class TargetInSight : TargetPrecondition<ShipHealth>
{
    protected override bool IsMet(IUtilityBrain brain, ShipHealth target) => /* line-of-sight check */ true;
}
```

If there is no target, or it isn't a `T`, a TargetValue scores 0 and a TargetPrecondition fails.

On the graph these nodes and their wires are lavender, the nodes have a lock-on icon (corner brackets around a dot), and their subtitle starts with **per target** (e.g. "per target · 10–45 · peak at 25"). Everything else is the same for every target. A plain Value like Health is read once per target and gives the same number each time. The graph warns when a utility has per-target nodes but no For Each, or has For Each with no per-target nodes.

How it works, each time the brain evaluates:
1. The utility asks its Targets node for the current list.
2. For **every** target, it sets `brain.Target` and scores the whole utility (Requires, Inputs, Combine, Weight).
3. It keeps the **highest** score, and that becomes the utility's score in the brain, competing with the other options as usual.
4. If it wins, `decision.Target` is the target that scored best (and `brain.Target` returns it between ticks), so "Attack" knows *who* to attack.

Only **per target** nodes change from one target to the next, so they decide which target wins. The other nodes only decide whether the utility wins.

A utility whose source finds no targets scores 0. The cost is one full scoring per target, so keep target lists short (nearest few enemies) and use Preconditions to drop bad targets early, since a failed Precondition skips that target's Inputs.

### Utility

Only needed for custom behaviour; the built-in Utility node covers the rest.

```csharp
[Serializable, Utility("Movement/Flee", "Get away when hurt and enemies are close.")]
[UtilityUsesInputs(typeof(Health), typeof(EnemyDistance))]   // optional: graph warns if these aren't wired in
public sealed class Flee : Utility
{
    // Optional hooks:
    protected override bool CanRun(IUtilityBrain brain) => true;   // extra gate in code

    // Default: inputs.MultiplyCompensated(). Must return 0..1.
    protected override float Combine(IUtilityBrain brain, UtilityInputs inputs)
    {
        float health = inputs.Score<Health>();            // curved 0..1 score of the wired Health node
        float distance = inputs.Score<EnemyDistance>(1f); // fallback when that node isn't wired
        return Mathf.Max(health, distance);
    }
}
```

`UtilityInputs` looks inputs up by their Value class:
- `Score<T>()` gives the curved score and `Raw<T>()` the raw number.
- `Has<T>()` tells you whether a node of that class is wired in.
- `IndexOf<T>(occurrence)` finds the second or later node of the same class; read it with `Score(i)` / `Raw(i)`.
- `MultiplyCompensated()` and `Average()` are ready-made ways to merge all the inputs.

A brain only picks the winner. Acting on it is up to your code: see **Actions** below.

### Actions: from decision to behaviour

Utilities only score. What the agent *does* is an **action**: a `UtilityActionId` asset (`Create > CQC > AI > Utility Action Id`) chosen on each Utility node's **Action** port. Several utilities can share one action. For example, "Flee: hurt" and "Flee: outnumbered" can both use `Flee`. Game code maps actions to behaviour by reference, never by name, and never needs to know which utility won:

```csharp
public sealed class ShipAIDriver : MonoBehaviour
{
    [SerializeField] private UtilityAgent agent;
    [SerializeField] private UtilityBrainId movement;
    [SerializeField] private UtilityActionId flee, strafe;

    private void OnEnable() => agent.DecisionChanged += OnDecision;
    private void OnDisable() => agent.DecisionChanged -= OnDecision;

    private void OnDecision(IUtilityBrain brain, BrainDecision decision)
    {
        if (brain.Id != movement)
            return;
        if (decision.Action == flee) { /* start fleeing */ }
        else if (decision.Action == strafe) { /* start strafing */ }
    }

    // Or poll: agent.GetBrain(movement).Current.Action == flee
}
```

`decision.Action` is null when the brain has no winner. `OptionName` is for logs and the debugger only.

**Ships:** you rarely write a driver like this. A ship behaviour (`ShipMoveBehaviour<T>`, `ShipFacingBehaviour<T>`, `ShipTriggerBehaviour<T>`) *is* a `UtilityActionId`, so you pick it on the Action port and `AIShipPilot` runs it. See `Assets/Scripts/Game/AI/Ship/README.md`.

### Brain id

Create one with `Create > CQC > AI > Utility Brain Id` (Movement, Shoot, Plan…). Assign it on the Brain node, and use the same asset in code.

## Response curves elsewhere

The same curve and editor work on any component or asset, not just in the graph:

```csharp
using CQC.Game.AI.Utility.Curves;

public sealed class Turret : MonoBehaviour
{
    [ResponseCurveAxis("Distance", "m")]                  // X axis title and unit (optional)
    [SerializeField] private ResponseCurve accuracy = new(0f, 50f);   // starts as a rising line over 0..50

    private float AccuracyAt(float distance) => accuracy.Evaluate(distance);
}
```

The inspector shows the field as a chart with a summary such as `0–50 m · S-curve, falling`. Click the chart to open the curve editor (IMGUI inspectors show an **Edit** button instead). Edits support Undo and prefab overrides like any other field. `Evaluate` doesn't allocate, so it's safe every frame. Reference `CQC.Game.AI.Utility.Curves` from your asmdef.

## Difficulty: different settings per difficulty

Use a **By Difficulty** node (blue, top of the add-node menu) to change any setting by the agent's difficulty, e.g. a Utility's Weight, a Cooldown, or a field on a Value node.

1. Create the difficulty assets once: *Create > CQC > AI > Utility Difficulty* (e.g. Easy, Normal, Hard).
2. Add a By Difficulty node and pick its type on the **Value** port (Float, Integer, Boolean, or any type a setting port uses).
3. In the Graph Inspector, add only the difficulties that **differ** under **Overrides**. Each one gets a port named after it.
4. Fill in the values and wire **Value** into the setting:

```
Hard:    2
Default: 1     ← Easy and Normal use this
```

At runtime the agent supplies the difficulty: set it on the `UtilityAgent` component, or from code with `agent.Difficulty = hard`. It can change during a match: brains switch to the new values on their next evaluation and keep their current decision, Commit Time and Cooldown. An agent with no difficulty, or one no node lists, uses Default.

How it works: the importer compiles the graph once with every By Difficulty node at Default, then once more for each difficulty listed anywhere in the graph. The agent runs the copy for its difficulty, so nothing is looked up per tick. Curves can't vary by difficulty (they are not ports); use a By Difficulty on the Weight, or on a Value's settings, instead.

The graph warns about a By Difficulty that isn't wired into anything, and about an empty or repeated entry under Overrides.

## Subgraphs: reuse a group of nodes

When the same few nodes appear over and over (say Health, Enemy Distance and a Max that together mean "Threat"), put them in a **subgraph** and use that one node everywhere instead.

1. Right-click in the graph and create a subgraph, or turn selected nodes into one. You can also drag another `.utilityai` file in to use it as a subgraph across graphs.
2. Inside the subgraph, add an **output** in the blackboard (outputs and inputs can only be scores). Wire the score you want to share into it.
3. Optionally add **inputs**, to pass a Value in from outside.
4. Back in the main graph, the subgraph is one node. Wire its output into a Utility's Inputs or an Operation, like any Value.

When the graph is compiled, the subgraph is unpacked, so it costs nothing at runtime. The graph warns about a subgraph output or input with nothing wired to it. Live scores aren't drawn inside subgraphs yet.

## Game-mode layers: one core brain, extras per mode

A bot runs one **core graph** (`Assets/Data/AI/Graphs/ShipCore.utilityai`) plus an optional **mode layer**
(`Assets/Data/AI/Graphs/Modes/<Mode>.utilityai`), set on the mode's `GameModeDescription` (**Bots > Bot Brain Layer**).
The bot installer passes it to `UtilityAgent.SetGraphs(core, layer)`; `UtilityGraphLayering.Merge` combines them once
per build/difficulty change:

- The layer's utilities are appended after the core's.
- A layer Brain node with the same Brain Id as a core brain adds its options to it (**Layer Merge = Add**, default)
  or swaps the core options out (**Replace**). The core brain's Momentum, Tick Interval etc. always win.
- A brain only in the layer is added whole.

So a mode layer is just a graph with Brain nodes (usually only `MovementBrain`) and the mode's utilities. It can drag in
value subgraphs from the core as usual. Implemented: Capture the Flag and Deathmatch.

## Multiple brains

All brains on one agent run **side by side**, and each picks its own winner, so Movement can strafe while Shoot fires.
- **Snapshots**: a brain reading a sibling (`brain.Agent.GetBrain(planId).Current`) sees that sibling's previous decision, so evaluation order never matters.
- **Shared utilities**: a utility wired into several brains is scored once per tick.
- **Tick interval**: each brain has its own interval (0 = every frame). `UtilityAgent.Schedule` can override it per brain or scale all brains.
- **Phase offset**: by default it is randomised per Start, so agents don't all evaluate on the same frame. Use a Fixed seed for repeatable debugging.

## Assemblies

| Assembly | Contents | Compiled when |
|---|---|---|
| `CQC.Game.AI.Utility` | Interfaces, `Utility`, `UtilityAgent`, brains | always |
| `CQC.Game.AI.Utility.Editor` (+ `.Generator`) | Graph, nodes, importer, node generator, agent inspector | Editor |
| `CQC.Game.AI.Utility.Debugging` (+ `.Editor`) | Decision recorder; `Window > CQC > AI > Utility AI Debugger` | `CQC_DEBUG_AI_DECISIONS` |
| `CQC.Game.AI.Utility.Examples` | Placeholder nodes for `LayoutExample.utilityai` | `UTILITY_GRAPH_EXAMPLES` |

## Debugger (`CQC_DEBUG_AI_DECISIONS`)

During Play, open `Window > CQC > AI > Utility AI Debugger` (or click the button on the `UtilityAgent` inspector) and pick an agent. Each brain gets a column with:
- the current winner, with every option's score as a bar,
- a timeline you can scrub; hover a tick mark to see why the decision changed,
- a **Why** breakdown: failed requirements, then each input's raw value → score, then momentum.

**Show on Graph** (on by default) also draws the live scores onto the agent's graph while it's open:
- each Value's output shows `raw → score`, including Values feeding an Operation,
- each Operation shows its merged score,
- each Utility shows its score, or `blocked` when a requirement fails,
- each Precondition shows `pass` / `fail`,
- each Brain shows its winner.

Node accent bars fill with the score, and the winning wire into each Brain is thickened and animated while the losing ones fade. It clears when you leave Play.

It records only while connected, and recording doesn't allocate.

## Threading

Scoring stays on the main thread. Values read Unity objects, which only works on the main thread, and scoring a brain costs microseconds. For expensive sensing, batch the queries instead, e.g. `RaycastCommand` or a shared per-frame target cache.
