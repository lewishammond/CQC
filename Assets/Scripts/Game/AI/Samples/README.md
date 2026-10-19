# AI samples

| File | What it shows |
|---|---|
| `Content/AI Sandbox.unity` | Two Starter Bots, one Standard Pilot and a target dummy fighting each other. Press Play, then open **CQC ▸ AI ▸ AI Debugger**. |
| `Content/Starter Bot.botbrain` | A small brain with one idea per action. Every action and consideration is named after what it is for. |
| `Content/Threat Level.botbrainpart` | A reusable brain part: "how dangerous is this enemy?" |
| `Content/Starter Bot Profile.asset` | The difficulty profile that connects the Starter Bot brain to a skill level. |
| `Boost/SampleBoost.cs` | How to add a new ship mechanic that players and bots can both use. |
| `Sandbox/SampleScriptedControlSource.cs` | The smallest possible "pilot": anything that fills in a control frame can fly a ship. |

To reset the samples to their originals, use **CQC ▸ AI ▸ Samples ▸ Build AI Samples**.

## Try this in the sandbox

1. Press Play. Open the AI Debugger and click **Starter A**.
2. Watch the **Movement** tab. *Chase Target* wins while the bot is healthy. When its health drops below
   `FleeHealth`, *Run Away When Hurt* takes over.
3. Open `Starter Bot.botbrain` and press **Live Graph** in the debugger. The action nodes fill up by score.
4. Change `PreferredRange` in the Blackboard to 25 and save. The bots now hang back.
5. Select the `AI Sandbox` object. Swap a bot's profile to `Assets/Data/AI/Bot Easy` or `Bot Hard`, or add more
   target dummies.

## Walkthrough: adding a mechanic (Boost)

`Boost/SampleBoost.cs` adds a forward speed burst with a cooldown, in four steps.

### Step 1 — a button id

```csharp
[ShipButtonId("Sample Boost")] public const int BoostIndex = ShipButtons.FirstCustomIndex;
```

Ids 0–15 are reserved for built-in buttons. New mechanics use `FirstCustomIndex` (16) and up. The name appears in the
**Button** dropdown in the inspector. In brain graphs, type the name (or the number) into a node's **Button** field.

### Step 2 — the mechanic

`SampleBoostMechanic : ShipMechanic` reacts to its button in `OnPressed`. It reports `IsReady` and `Cooldown01`, so
the HUD and bots can tell when it can be used. Add it to a ship (next to `ShipControls`) and it works for whoever
presses the button: a player, a bot or a script.

For players, add a binding for *Sample Boost* to the ship's `PlayerShipControlSource`, the same way Secondary Fire is
bound.

### Step 3 — bots can already use it

You don't need any AI code for this step. In a brain, add these:

1. The **Abilities ▸ Use Ability** action, with `Sample Boost` typed into its *Button* field.
2. A consideration fed by **Ability Ready** (with *Button* set to `Sample Boost`), so the bot only tries when the boost is charged.
3. Any other considerations for *when* to boost, for example *Distance* (inverted) or *It's Pointing At Me*.

### Step 4 (optional) — teach bots something new

When the built-in inputs and actions don't cover what you need, write your own:

- **`SampleBoostAction`** is an action. It presses the button in `Enter` and releases it in `Exit`.
  - `[BotAction(...)]` gives it an id, a title, a channel and the tooltip designers see.
  - `Targets = TargetKind.CurrentTarget` lets its considerations ask about the target.
- **`SampleDangerInput`** is an input that returns 0–1: "the target is close **and** pointing at me".
  - `BotParam Range` becomes a port that designers can type into or wire up.

After a recompile, both appear in the graph's right-click menu. The Starter Bot uses them in
*Boost Out Of Danger (sample action)*.

### Rules for your own inputs and actions

- Return values from 0 to 1 from an input. Use a `BotParam` for any number a designer might want to tune.
- Don't allocate (`new`, LINQ, string building) in `Evaluate` or `Tick`. They run every frame for every bot.
- Never rename an id once a graph uses it, because graphs save the id.
