---
name: cqc-sim-harness
description: Read BEFORE running, changing or explaining the CQC bot simulation harness, which plays bots-only matches to measure balance, map design and fun and to catch bugs. Covers Sim Batch assets, A/B variants and field overrides, SimApi via unity command eval, the SimResults reports (report.html, flags.md, summary.json, per-run events/samples), red flags (stuck, circling, thrashing, objective never scored, no flag bases, console errors), metrics and how to read them, the CQC_SIM_HARNESS define, and how to diagnose a flag. Use whenever someone wants to "simulate", "run bots", "balance test", "check a map", "find bugs with bots", "is X fun", or compare two settings.
---

# CQC bot simulation harness

Bots play real matches through the normal LoadingScene flow, with no humans. A recorder only observes; it never changes gameplay. After each batch you get raw data, metrics, red flags and an HTML report.

## Gate: `CQC_SIM_HARNESS`

- All harness code compiles only when this define is set. It is on the **WindowsDev Mono** build profile, which must be the active profile for the Editor to compile the harness. It is never on Playtest or release profiles.
- Harness assemblies use `defineConstraints`:
  - `CQC.Game.Simulation` (runtime)
  - `.Analysis` (pure C#, no Unity)
  - `.Editor`
  - the test assemblies
- Gameplay code has only these hooks:
  - `MatchSpawning/SimSpawnHooks.cs`, inside `#if CQC_SIM_HARNESS`. It lets a bot pilot fly a player's ship.
  - One `#if` block in `DefaultMatchSpawnBehaviour`.
- Gameplay assemblies must never reference a harness assembly. To prove the define is really off, compile the changed gameplay assemblies without it (see the offline compile memory).
- Not gated, and real features: `Bot.Ship` / `BotRequest.Ship` (a bot's own ship; null borrows a player's).

## How a run works

`SimDriver` runs one batch inside one Play Mode session. For each variant × run it does the following:

1. Seed: `UnityEngine.Random.InitState(seed)` and a seeded `System.Random` for ship picks.
2. Time: `captureDeltaTime = 1/60` and `timeScale = Speed`, so every frame advances Speed/60 game seconds regardless of frame rate.
3. Seat "camera slot" players (`new Player(id, default)`, no input), which keeps the split screen, HUD and results working. `SimSpawnHooks.PlayerAutopilot` hands their ships to the bot pilot installer.
4. Seat the bots. Ships come from the batch's pool (Fixed / RandomFromPool / RoundRobin).
5. Load `LoadingScene` and attach `SimRecorder` once the `MatchRunner` exists.
6. Wait for `MatchEnded`, or for the real-time timeout (flagged `NeverEnded`).
7. Analyse the run and write its files.

Field overrides (`SimOverrides`, done by reflection) apply per variant and are always restored. Nothing is saved.

## Running it (Claude)

Take `Temp/unity-editor.lock` first and release it afterwards. Call everything through `unity command eval` with fully qualified names:

```
CQC.Game.Simulation.Editor.SimApi.RunBatch("Assets/Data/Simulation/Batches/Smoke_TestLevel.asset")
CQC.Game.Simulation.Editor.SimApi.RunQuick("TestLevel", "Deathmatch", 4, 3, 4f, 120f)   // map, mode, pilots, runs, speed, matchSeconds
CQC.Game.Simulation.Editor.SimApi.Status()            // poll every ~8 s; done when it no longer starts with "Running"/"Starting"
CQC.Game.Simulation.Editor.SimApi.LastOutputFolder()
CQC.Game.Simulation.Editor.SimApi.Stop()
```

- Play Mode stops by itself when the batch is done.
- In the Editor at 4×, a 60 s match takes about 40 s of real time (the frame rate is the limit).
- Headless entry: the Explicit PlayMode test `SimBatchRunnerTests.RunBatchFromEnvironment`. It reads the batch path from env `CQC_SIM_BATCH` or from `Temp/sim-batch.txt`. In the open Editor run it with `run_tests --filter_type testName --include_explicit true --async_tests true` and poll `Temp/pipeline_test_status.json`. With the Editor closed, use `unity test . --mode PlayMode` plus the env var.

Batches live in `Assets/Data/Simulation/Batches/`:

| Batch | What it runs |
|---|---|
| `Smoke_TestLevel` | 1 × 45 s |
| `Deathmatch_TestLevel` | 10 runs |
| `CTF_BlackglassReach` | 10 runs |
| `KothBlackglass` | King of the Hill (Solo) on BlackglassReach_KOTH, 4 pilots, 10 runs |
| `Example_WeaponDamage_AB` | damage 3 vs 6, 10 runs each |

Thresholds are in `Assets/Data/Simulation/SimThresholds.asset`.

## Output: `SimResults/<batch>/<yyyyMMdd-HHmmss>/` (gitignored)

| File | Contents |
|---|---|
| `flags.md` | Read this first. Red flags per variant with counts, then per run with pilot, time window and position. |
| `report.html` | For people: flags, metric tables with healthy bands and baseline comparison ("likely real" = more than 2× the standard error), win rates with Wilson 95% ranges, ship matchups, heatmaps. |
| `summary.json` | Everything aggregated. |
| `runs/v<variant>-r<run>/run.json` | Info, pilots, events, 4 Hz samples, scores. |
| `runs/v<variant>-r<run>/metrics.json` | That run's metrics. |
| `runs/v<variant>-r<run>/events.ndjson` | One event per line, with the type spelled out. |
| `runs/v<variant>-r<run>/samples.csv` | `t,pilot,x,y,vx,vy,heading,health01,alive` |

- Pilot ids are `ShipOwner` ids: players 1+, bots 100+.
- `ActionChanged` events (`Brain:Action`) are each bot's decision trace.

## Diagnosing a flag (report, don't fix)

The user's rule: Claude diagnoses and reports with evidence; the user decides on fixes.

1. Open `flags.md` and pick the run folder and the pilot/time window.
2. Pull that slice of `samples.csv` (positions, speed, alive) and the `ActionChanged` / `Damage` / `Flag*` events around it from `events.ndjson`.
3. Compare against the level: `LevelEditorApi` validation, markers and spawns (load `cqc-level-editor`).
4. For AI issues, compare against the brain graphs (load `cqc-ai`).
5. Report the likely cause, with numbers, file paths and times.

Typical causes:

| Flag | Usual cause |
|---|---|
| `NoFlagBases` | The level has no Flag Base markers. Found on BlackglassReach_CTF on 2026-11-05. |
| `NoHillZones` | King of the Hill level with no hills (Objective Zone markers); run `koth-eval/SetupKothLevels.txt` or AddHill. |
| `HillNeverHeld` | No route to the hills, the KOTH layer (`Graphs/Modes/KingOfTheHill.utilityai`) never wins, or the hill is always contested. |
| `FlagNeverTaken` / `ObjectiveNeverScored` | No route (nav grid), the CTF layer never wins, or carriers die or circle. For Hill: held but no score (ScoreOnHold / HillHeld). |
| `Circling` | A Move behaviour orbits a target or a goal it can't reach. |
| `Stuck` | Wedged against geometry, or a Move with no target. |
| `Thrashing` | Two utilities with near-equal scores. ShootBrain is ignored by default because Fire/Hold pulses with every shot. |
| `ConsoleErrors` / `ConsoleWarnings` | Read the text. Warnings are recorded from loading onwards. |

## King of the Hill

- `Info.Objective` is `"Hill"` when the mode has `HillSelectionRule` (or the level has `HillZone`s); `Info.HillZones` = most hills seen.
- Events (appended to `SimEventType`): `HillCaptured` (A = holder ship, B = previous holder), `HillContested`,
  `HillMoved`, `HillNeutral`, `HillLive`; Value = hill index, X/Y = hill centre.
- Metrics (Objective group): `HillHoldShare` and `HillContestedShare` (of live-hill time), `TimeToFirstHold`,
  `HillsVisited` (expect 3+ with Random selection). Computed by `SimRunAnalyzer.HillTimeline`.
- Red flags: `NoHillZones`, `HillNeverHeld`, `ObjectiveNeverScored` (held but never scored).
- `SimBatch.ScoreLimit` also overrides `HoldLimitRule` (seconds held).

## Where to extend

| Change | Where |
|---|---|
| New metric | `Analysis/SimRunMetrics.cs` (`SimRunAnalyzer.Analyze`), plus a key and a plain-language entry (label, meaning, healthy band) in `Analysis/SimMetricCatalog.cs`. The report picks it up automatically. |
| New red flag | `Analysis/SimRedFlagDetector.cs` (a code in `SimFlagCodes`), plus its threshold in `SimThresholdValues`. |
| New recorded event | Add it to the end of `SimEventType` (it's stored as a number), then subscribe in `SimRecorder` to an **existing** gameplay event. Gameplay must not know the recorder exists. |
| New batch option | `SimBatch` (data) + `SimDriver.SetUpMatch`. |

Analysis is pure C#, so cover it with EditMode tests on synthetic runs (`Assets/Tests/EditMode/Simulation`).

## Reading results

- Bots aren't humans. Trust **differences** (variant vs baseline, map vs map) more than absolute numbers. Use about 10 or more runs per variant before believing a difference.
- Win rates: in free-for-all, expect about 1 ÷ pilots; in teams, 50%. Ranges that overlap mean no real difference yet.
- Healthy bands in the catalog are rough starting points. Tune them as you learn what good matches look like.
