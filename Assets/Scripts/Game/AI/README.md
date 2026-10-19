# Bot AI — designer guide

Bots fly the same ships as players, with the same controls, so anything a player can do, a bot can do. You decide
*what* a bot wants to do by drawing a **brain** graph. Programming is only needed for brand-new kinds of decisions.

**Quick start:** open `Samples/Content/AI Sandbox.unity`, press Play, then open **CQC ▸ AI ▸ AI Debugger** and click
a bot. Its brain is `Samples/Content/Starter Bot.botbrain`. If the sample files are missing, run
**CQC ▸ AI ▸ Samples ▸ Build AI Samples**.

---

## 1. How a bot thinks

A brain is a list of **actions**, for example *Chase*, *Run Away* or *Shoot*. Several times a second the bot scores
every action from 0 to 1 and does the best one.

Actions are split into four **channels**. Each channel picks its own winner, so a bot can run away *and* shoot at the
same time:

| Channel | Decides | Examples |
|---|---|---|
| Targeting | who to focus on | Pick Target, No Target |
| Movement | where to fly | Wander, Chase, Circle Strafe, Run Away, Search Last Seen, Go To Point, Stay Put |
| Weapons | where to aim and when to shoot | Shoot, Aim Without Shooting, Hold Fire, Face Travel Direction |
| Abilities | extra buttons (boost, flight assist…) | Use Ability, Flight Assist, Don't Use Abilities |

Each channel runs in that order, top to bottom. So Movement and Weapons always know the target that Targeting just
picked.

### An action's score

Each action has a set of **considerations**: the blocks inside the action node. A consideration answers one question
with a number from 0 to 1, such as "how close is the target?" or "am I hurt?". The action's score is all of its
considerations **multiplied together**, then multiplied by the action's **Weight**.

- Because the scores are multiplied, a single 0 vetoes the whole action. "Run Away" with *Health below Flee Health* = 0
  never happens while you're healthy.
- An action with no considerations scores exactly its Weight. That makes a good fallback: *Wander* with weight 0.1
  wins only when nothing else scores above 0.1.
- Adding more considerations doesn't unfairly drag a score down; the brain compensates for that.

### Actions with targets

Some actions are scored once **per target**:

- *Pick Target* is scored once for every enemy the bot knows about, and the best one becomes the bot's target.
- *Chase*, *Shoot* and similar actions are scored against the current target.

Inputs in the **Target** category ("Distance", "Can See It", …) describe the target being scored. Inputs in the
**Self** category describe the bot itself.

### Sticking with a choice

| Setting on the action | What it does |
|---|---|
| **Weight** | Multiplies the score. Use it to rank actions: 1 is normal, above 1 is a priority, 0.1 is a fallback. |
| **Momentum** | A bonus while the action is already running, so the bot doesn't flip-flop between two close scores. |
| **Stick With It (s)** | Once chosen, the action can't be replaced for this many seconds. |

---

## 2. Your first bot

1. In the Project window, choose **Create ▸ AI ▸ Bot Brain** and open the new brain.
2. Right-click the graph and choose **Add Action ▸ Movement ▸ Wander**. Set its *Weight* to 0.1.
3. Add **Targeting ▸ Pick Target**. In the action, click **Add a Block ▸ Consideration**. Right-click the graph,
   choose **Add Input ▸ Target ▸ Distance**, and wire it into the consideration. Tick **Invert**, so the
   closest enemy scores highest.
4. Add **Movement ▸ Chase**, with a consideration fed by **How Sure I Am**.
5. Add **Weapons ▸ Shoot**, with a consideration fed by **Can Hit It**.
6. Save the graph. To use the brain, make a **Bot Difficulty Profile** (Create ▸ CQC ▸ AI) and drag the brain into
   it. Then put the profile on the `AI Sandbox` object's bot list, or in `Assets/Data/AI/Bot Difficulties`.

Problems show up as warnings and errors on the nodes and in the Console, for example a broken formula, a Target input
inside an action that has no target, or an empty brain.

---

## 3. Response curves

A consideration turns its input (0–1) into a score (0–1) using a curve. The node shows a preview of the curve. In Play
Mode it also shows a dot at the current value.

| Curve | Shape | Good for |
|---|---|---|
| Linear | a straight line | "more is better" |
| Polynomial | a bend. Exponent 2 is slow and then fast; 0.5 is fast and then slow | "only really matters when it's high", or the opposite |
| Logistic | an S-shape | a soft threshold |
| Logit | the reverse S-shape | stretching out the middle values |
| Sine | a wave | rare. Use it for things that repeat |
| Step | 0 below *X Shift*, 1 above it | a hard yes/no, e.g. "in danger > 0.5" |
| Bell | a hump that peaks at *X Shift* | "best at a certain value", e.g. the ideal range |
| Custom | a curve you draw | anything else |

The other settings:

- **Invert** flips the curve, so "near" becomes "far".
- **Slope**, **Exponent**, **X Shift** and **Y Shift** stretch and move the curve.

The result is always clamped to 0–1, so no setting can break a decision.

---

## 4. Formulas

A **Formula** node does maths on its inputs. Each name you type becomes an input port. For example,
`clamp((distance - range) / range + 0.5, 0, 1)` creates the ports *distance* and *range*.

- **Operators:**
  - Arithmetic: `+ - * /`
  - Comparisons: `< > <= >= == !=` (each gives 1 for true, 0 for false)
  - Logic: `&& || !`
- **Functions:**
  - `min(a,b)`, `max(a,b)`, `clamp(x,lo,hi)`, `clamp01(x)`/`saturate(x)`
  - `abs`, `sign`, `floor`, `ceil`, `round`
  - `sqrt`, `pow(x,p)`, `exp`, `log`, `sin`, `cos`
  - `lerp(a,b,t)`, `invlerp(a,b,x)`, `remap(x,a,b,c,d)`
  - `step(edge,x)`, `smoothstep(a,b,x)`, `if(cond,then,else)`
- **Constants:** `pi`, `e`, `true`, `false`.

If a formula has a mistake, the node points at the part that's wrong.

---

## 5. Variables and difficulty

**Variables** in the Blackboard (on the left of the graph), such as `PreferredRange` and `FleeHealth`, are named
numbers. Drag one into the graph to use it.

Difficulty profiles can override variables by name, so one brain can play differently at each difficulty:

- In `Assets/Data/AI`, *Bot Easy* runs away sooner (`FleeHealth` 0.45) and keeps further back (`PreferredRange` 18).
- *Bot Hard* sets `FleeHealth` to 0.2 and `PreferredRange` to 11.

A **Bot Difficulty Profile** sets:

- **Ships** the bot may fly, and how to pick one.
- **Brain**.
- **Skill**:
  - how often it thinks (Decisions Per Second) and how quickly it reacts (Reaction Time);
  - what it can see (Sight Range, Field Of View) and how long it remembers enemies;
  - how well it aims (Aim Error, Lead Accuracy, Fire Tolerance);
  - how predictable it is (Top Choices, Score Noise).
- **Brain Overrides**: variable name → value.

`Assets/Data/AI/Bot Difficulties` maps Easy, Normal and Hard to profiles. The bot setup menu and the
**Start Level** toolbar (**Bots** and **Bot Difficulty**) use that mapping.

---

## 6. Brain parts

A **Bot Brain Part** (Create ▸ AI ▸ Bot Brain Part) is a reusable piece of graph. For example,
`Samples/Content/Threat Level.botbrainpart` works out how dangerous an enemy is.

- In the part, **Input** variables become ports on the node that uses the part. **Output** variables become its
  results.
- To use a part, drag it from the Project window into a brain.
- Changing a part updates every brain that uses it.

---

## 7. Debugging

- **CQC ▸ AI ▸ AI Debugger** (in Play Mode):
  - Pick a bot to see each channel's actions, ranked by score. Click an action to see its considerations:
    each input, its curve and the score it gave.
  - The timeline at the bottom shows the last 30 seconds of choices.
  - **Pause Bots** / **Step** freeze the bots' thinking so you can inspect it.
  - **Live Graph** fills the action nodes in the open brain by score and shows values on the wires.
- **Scene view gizmos** (select a bot's ship):
  - sight range and cone;
  - remembered enemies;
  - steering, aim and lead.

---

## 8. Troubleshooting

| Symptom | Likely cause |
|---|---|
| Bot never does an action | One of its considerations is always 0. Look at the breakdown in the AI Debugger. |
| Bot flips between two actions | Raise *Momentum* or *Stick With It* on one of them. |
| Target inputs read 0 | The action has no target. Only targeted actions (Pick Target, Chase, Shoot…) can ask about one. |
| Brain changes don't apply | Save the graph; the brain re-imports when it's saved. Check the Console for errors. |
| Bot ignores an ability | Is the ship carrying that mechanic? Is the action's Button set to it? Check *Ability Ready*. |

---

## For programmers: adding to the library

- **New mechanic:** see `Samples/README.md` (the Boost walkthrough). Bots can use any mechanic through
  *Use Ability* with no AI code.
- **New input:** write a `[Serializable]` class with `[BotInput(id, title, category, description)]` that derives
  from `BotInput` and overrides `Evaluate(BotContext)`. Return a 0–1 value. `BotParam` fields become ports, and their
  `[Tooltip]` text is shown to designers.
- **New action:** write `[BotAction(id, title, channel, description, Targets = …)]` on a class deriving from
  `BotAction`, and implement `Enter`, `Tick` and `Exit`. Steer, aim and press buttons through `bot.Intent`.
- **Ids are saved in graphs:** never rename one.
- **No allocations in `Evaluate` or `Tick`:** they run every frame for every bot.
- New types appear in the graph's right-click menu after a recompile.

Code layout:

| Folder | Contents |
|---|---|
| `Core` | curves, the formula language and scoring |
| `Runtime` | agents, perception, steering, piloting, and the built-in inputs and actions |
| `Bots` | difficulty profiles, the bot database and spawning |
| `Editor` | the graph editor and importer |
| `Debugger` | the AI Debugger |
| `Samples` | the samples |
