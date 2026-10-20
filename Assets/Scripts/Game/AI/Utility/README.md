# Utility AI Graph — framework

This folder holds the framework only. No AI behaviour ships here: no ship providers, preconditions or actions.
You author `.utilityai` graphs in Graph Toolkit, and a `UtilityAgent` component evaluates them.

```
[Input blocks] ─┐                      ┌─► [Brain: Movement] ─► winner + why
[Preconditions]─┤► [Utility] ─► (math)─┤
                │                      └─► [Brain: Shoot]    ─► winner + why
```

## Assemblies

| Assembly | Contents | Compiled when |
|---|---|---|
| `CQC.Game.AI.Utility` | Interfaces, curves, combiners, selectors, `ScoreProgram`, `UtilityBrainSet`, `UtilityAgent` | always |
| `CQC.Game.AI.Utility.Editor` | Graph Toolkit graph, nodes, compiler/validator, importer, node generator, agent inspector | Editor |
| `CQC.Game.AI.Utility.Debugging` | `UtilityDecisionRecorder` (ring-buffer history) | `CQC_DEBUG_AI_DECISIONS` |
| `CQC.Game.AI.Utility.Debugging.Editor` | `Window > CQC > AI > Utility AI Debugger` | Editor + `CQC_DEBUG_AI_DECISIONS` |

Toggle `CQC_DEBUG_AI_DECISIONS` per Build Profile under **CQC Defines**.

## Concepts

- **Input**: an `IUtilityValueProvider` returns a raw value (m/s, metres, ammo…). Pick one of three modes:
  - **Raw** passes the value through as is. Clamp 0..1 is optional; turn it off only for pure values fed to math nodes.
  - **Normalised** remaps Min..Max to 0..1.
  - **Curve** normalises, then applies a wired curve node.
  
  Each input also has a **Weight**.
- **Precondition**: an `IPrecondition` acting as a hard gate. If any precondition fails, the utility scores 0 and its inputs are not evaluated. **Negate** flips the precondition.
- **Utility**: a context node. Stack Input and Precondition blocks inside it. The **Combiner** merges the input scores; the default is Multiply (compensated), the IAUS standard. **Weight** multiplies the result.
- **Math** (`Add`, `Subtract`, `Multiply`, `Divide`, `Min`, `Max`, `Power`, `Invert (1-x)`, `Negate (-x)`, `Clamp 0..1`, `Remap`, `Curve`) can sit between a Utility and a Brain.
  - **Input `A` carries the option's identity.** Following `A` back must reach exactly one Utility.
  - `B` and the other inputs are modifiers: inline values, Graph Toolkit constants or variables, or other utilities' scores.
- **Brain**: a decision layer identified by a `UtilityBrainId` asset (create one via `Create > CQC > AI > Utility Brain Id`). Each wire into **Options** is one choice. The brain also has:
  - **Selector**: default Highest Score.
  - **Momentum**: the current winner's score is multiplied by (1 + momentum), which stops flip-flopping.
  - **Minimum Score**: options below it never win.
  - **Tick Interval**: 0 means every frame.

### Multiple brains

All brains on one agent run **side by side**. Each picks its own winner, so Movement can strafe while Shoot fires.

- **Snapshots:** a brain reading a sibling (`brain.Agent.GetBrain(planId).Current`) sees the sibling's **previous published** decision. Evaluation order never matters.
- **Shared utilities:** a utility wired into several brains is scored **once per tick**. Its `IUtilityBrain` argument is the first due brain that needed it.
- **Scheduling:** each brain ticks on its own interval. `UtilityAgent.Schedule` can override intervals per brain id and has a global **Tick Rate Scale**.
- **Phase offset:** `TimeBased` (default) randomises the phase on each Start. `Fixed` uses a seed, for reproducible debugging. `None` disables the offset.

## Authoring flow

1. Create the graph: `Create > CQC > AI > Utility AI Graph`. This makes a `.utilityai` asset; double-click to edit.
2. Add a **Brain** and assign a `UtilityBrainId`.
3. Add a **Utility**, name it, and add Input/Precondition blocks to it.
4. Wire **Score** into the Brain's **Options**, directly or through math nodes.
5. Add `UtilityAgent` to a GameObject and assign the `.utilityai` asset. Its main object is the compiled `UtilityGraphAsset`.
6. Consume decisions: poll `agent.GetBrain(id).Current`, or subscribe to `agent.DecisionChanged`. Acting on decisions is up to your code.

Validation runs live in the graph and on import. It catches:
- unwired utilities,
- missing brain ids and duplicate brain ids,
- Min ≥ Max,
- missing types,
- math chains without a primary utility.

### Worked example: "slow down to shoot"

Utility **Shoot**:
- Input block *Ship/Speed*, Mode **Curve**, Min 0, Max 40.
- Wire a **Linear** curve node with **Invert** on into the block's Curve port.

At 30 m/s the input scores `1 - 30/40 = 0.25`, so shooting gets less likely the faster the ship goes.

## Extending

Graph Toolkit only shows node types marked `[UseWithGraph(typeof(UtilityAIGraph))]`. You don't write those nodes yourself:
- Mark your runtime class with the matching attribute below.
- `UtilityNodeGenerator` writes `Editor/Generated/UtilityGeneratedNodes.cs` after each domain reload, and only rewrites it when the set of types changes. You can also run `Tools > CQC > AI > Regenerate Utility AI Nodes`.
- Generated nodes refer to your type by name, so it can live in **any assembly**.
- Every public or `[SerializeField]` field becomes a port with an inline value. Ports can also be wired from constants or variables.

Rules for all extension types:
- `[Serializable]`, concrete, non-generic, with a parameterless constructor.
- Allocation-free in `GetValue`/`IsMet`/`Evaluate`, because they run every tick.
- Renaming or moving a type changes its generated node class and breaks existing graph nodes. Keep names stable, or re-add the nodes.

### Add an `IUtilityValueProvider`

```csharp
[Serializable, UtilityValueProvider("Ship/Speed", "Current speed in m/s.")]
public sealed class ShipSpeedProvider : IUtilityValueProvider
{
    [SerializeField] private bool forwardOnly;          // becomes a port on the Input block

    public float GetValue(IUtilityBrain brain)
    {
        // IShipMotion is illustrative: read whatever ship component exposes velocity (2D, XY plane).
        var motion = brain.Agent.GetCachedComponent<IShipMotion>();   // cached; no per-tick GetComponent
        return motion == null ? 0f : motion.Velocity.magnitude;        // raw units; the block normalises
    }
}
```

Appears as **Inputs › Ship › Speed** (block, inside Utility nodes).

### Add an `IPrecondition`

```csharp
[Serializable, UtilityPrecondition("Brains/Plan Is", "Passes while a sibling brain's winner is the given utility.")]
public sealed class BrainWinnerIs : IPrecondition
{
    [SerializeField] private UtilityBrainId brain;
    [SerializeField] private string utilityName;

    public bool IsMet(IUtilityBrain self)
    {
        IUtilityBrain other = self.Agent.GetBrain(brain);
        return other != null && other.Current.OptionName == utilityName;   // previous snapshot
    }
}
```

### Add a response curve shape

Derive from `ResponseCurve` (it handles clamping and Invert) or implement `IResponseCurve`:

```csharp
[Serializable, UtilityResponseCurve("Bell")]
public sealed class BellCurve : ResponseCurve
{
    [SerializeField, Range(0f, 1f)] private float centre = 0.5f;
    [SerializeField, Min(0.01f)] private float width = 0.2f;

    protected override float Shape(float x) => Mathf.Exp(-Mathf.Pow((x - centre) / width, 2f));
}
```

Curve nodes plug into an Input block's **Curve** port or into the **Curve** math node.

### Add a combiner or selector

Implement `IScoreCombiner` or `IUtilitySelector` and add `[Serializable, UtilityStrategy("Name")]`. The generator picks the right node kind from the interface. Wire combiners into a Utility's **Combiner** port and selectors into a Brain's **Selector** port.

### Add a hand-written `IUtility`

Use this for scoring that doesn't fit the input/curve model. Implement `IUtility` (`Name`, `InputCount`, `Evaluate`) and fill the `UtilityScoreTrace` so the debugger can explain it. Add it to a `UtilityGraphAsset` with `SetContent`; there is no graph node for it yet.

### Add a math op or other graph node

1. Add an op to `ScoreOpCode`/`ScoreProgram` (unary ops go in `Unary`, binary ops in `Binary`).
2. Add a node deriving from `MathNode` (unary) or `BinaryMathNode`, with
   `[Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Title")]`.
3. If the op needs parameters, emit them in `UtilityAIGraphCompiler.CreateOp`.

Any other node type also needs `[UseWithGraph(typeof(UtilityAIGraph))]`, plus `[UseWithContext(typeof(UtilityNode))]` for blocks. Without the attribute it won't appear, because the graph disables auto-inclusion.

## Debugger (`CQC_DEBUG_AI_DECISIONS`)

Open `Window > CQC > AI > Utility AI Debugger` (or use the button on the `UtilityAgent` inspector) during Play. Pick an agent, or select it in the Hierarchy with **Follow Selection** on. You get one column per brain:

- **Header + bars**: the current winner and every option's final score.
- **Timeline**: winner bands over time, with per-option score lines. Click or drag to scrub; hover a tick mark for why the decision changed.
- **Why**: preconditions, then each input's raw → normalised → score (weight), then math, then momentum.
- **Controls**: Paused freezes the view, not the game. You can step between decision changes, change the history length, export CSV to `Logs/UtilityAI/`, and Open Graph.

Recording happens only while the window is connected (`UtilityDecisionRecorder.Attach`). The buffers are preallocated, so recording doesn't allocate.

## Threading / jobs

Scoring stays on the main thread on purpose. Providers read Unity objects, and those APIs are main-thread-only, so a non-Burst job could only parallelise the cheap math, at the cost of scheduling overhead. The data is laid out so a Burst score job can be added later if profiling shows a need, e.g. many agents:
- the tick runs in two phases,
- `ScoreProgram` is unmanaged postfix ops,
- sibling reads use snapshots.

For expensive sensing, batch the queries instead, e.g. with `RaycastCommand` or a shared per-frame target cache.
