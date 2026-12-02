# Playtest report, 2026-11-18

**Build:** Editor 6000.7.0b9, WindowsDev Mono profile, branch `main` at `80060b93`.
**Maps:** `BlackglassReach_CTF`, `BlackglassReach_KOTH`. TestLevel excluded by request.

## How this was tested, and what it can't tell you

Every finding below comes from something I ran or saw. Raw data is in `SimResults/` (gitignored). Screenshots are in `Temp/playtest-shots/` (not committed).

| Method | Coverage |
|---|---|
| Bots-only sim harness, CTF batch | 10 runs, 4 pilots (3 bots + 1 camera-slot ship), up to 300 s, 4x speed |
| Bots-only sim harness, KOTH batch | 10 runs, 4 pilots, up to ~460 s |
| Bots-only sim harness, Deathmatch | 1 run, 90 s, 4 pilots (spot check only) |
| Live inspection of a running match | Game-view screenshots of a KOTH match, plus live AI state |
| Menu screenshots | Main menu, join screen (empty) |

**Not covered, so treat as unknown:**
- Ship handling and weapon feel. Bots can't judge this. You need to playtest it.
- Human join flow. A synthetic keyboard press didn't register in two attempts, probably because the Editor wasn't focused. I did not see a joined player, ship select, map or mode select, settings, or the results screen.
- Real split-screen. The harness seats a single camera slot, so I only saw one viewport.
- Audio. I can't hear it.
- All ships in the batches were `TestShip` (see the first item under Priority 3).

## Read this first: the bots couldn't shoot at the start of this session

When I started, bots flew to each other and sat still without firing. Cause: the compiled AI graph in the Unity cache was stale, left over from before the Unity upgrade and the `OwnWeaponCharge`→`OwnEnergy` rename. The "Fire" options had an empty score operation that always scored 0, so "Hold fire" (0.165) always won.

**Fix:** I force-reimported `ShipCore.utilityai`. A re-run then showed 1,499 shots and 4 kills in 90 s. No repo files changed, so **a fresh clone or build is not affected**.

**Action for you:** if the editor looks like this again after an upgrade, reimport `Assets/Data/AI/Graphs/ShipCore.utilityai` before debugging anything. Consider adding an EditMode test that fails when any Utility has an empty `ScoreOperation`.

## Headline numbers

| | CTF (10 runs) | KOTH (10 runs) | KOTH on 2026-11-08 |
|---|---|---|---|
| Match length | 263 s avg (207–300) | 461 s | 415 s |
| Ended on score (not timeout) | 70% | 30% | 80% |
| Kills per minute | 1.8 | 7.3 | 6.7 |
| Time to first fight | 10 s | 4.8 s | 3.4 s |
| Accuracy | 36% | 51% | 54% |
| Lead changes | 0 | 6.5 | 4.2 |
| Share of arena never visited | 78% | 78% | 78% |
| Power-ups per minute | 3.9 | 1.3 | 0.7 |

KOTH is within noise of the 8 Nov baseline apart from fewer matches ending on score (30% vs 80%) and more power-ups. CTF gets 4 captures per match on average, first capture at ~74 s.

## Priority 1: worth acting on

### 1. About 78% of the arena is never used
Both maps show 74–82% "unvisited" across all 20 runs. Fights and hill holds concentrate in a small area. This is the largest design finding in the data.
- **Do:** check the Level Editor heatmaps in each `SimResults/*/report.html`. Either shrink the playable area, or add objective or power-up pulls to the empty regions.
- **Verify:** `UnvisitedShare` under ~0.5 on the same batches.

### 2. CTF has far less combat than KOTH, and no lead changes
CTF: 1.8 kills/min and 0 lead changes in 10 runs. KOTH: 7.3 kills/min. Matches are decided by who captures first.
- **Do:** playtest CTF with humans to see whether it feels slow. If it does, look at flag-carrier speed, carrier visibility, and the bot "escort/defend" weights in `Graphs/Modes/CaptureTheFlag.utilityai`.

### 3. Bots go idle for 30+ seconds in a standoff
In CTF run 7, two bots stopped dead at (58,-19) and (52,-7) from 174 s to 206 s with no decisions logged, then resumed together. The harness flagged `Stuck` in 3 of 10 CTF runs. KOTH raised 98 `Stuck` episodes, but most cluster around the hills at (20, 0–40), so many are bots legitimately sitting in a hill, not bugs.
- **Do:** look at what holds both in `HoldRange` with the target in range. If it isn't a bug, make bots reposition after ~5 s of no progress.
- **For players:** a human opponent who camps will look the same. Hill holding is very static (see 8).

### 4. Death screen is hard to read
In `Temp/playtest-shots/koth3.png` the "PILOT OFFLINE / RESPAWN IN 1" text covers most of the screen. The hill ring and crown icon draw through the letters, so "RESPAWN IN" reads as "RESPAWN N". The killer name ("BOT3 GOT YOU") is small and low-contrast beside it.
- **Do:** dim or hide the hill ring while the death overlay is up, and make the killer line larger. Follow `cqc-ui-style`.

## Priority 2: polish

### 5. Top-left health/energy readout is tiny
At 1280×720 the segmented bar is about 130 px wide and hard to parse (`koth1.png`). The hill-score text at top right is much larger.
- **Do:** check at 1080p and at split-screen sizes (not tested here). Consider scaling with viewport.

### 6. Bot name in the hill announcement
Frame 1 shows "A PILOT TOOK THE HILL". Frame 2 shows "CAM1 TOOK THE HILL". The first is the generic fallback. If that was a bot, it should use the bot's callsign like the kill message ("BOT3 GOT YOU") does.

### 7. Facing flips many times per second
The harness flagged "Thrashing" in 10 of 10 CTF and 10 of 10 KOTH runs: a bot's facing decision changes 9–15 times in 2 s. This shows as an aim twitch.
- **Do:** raise the Commit Time on the facing options or add hysteresis. Bots look jittery to a human.

### 8. Hill-holding is a sit-still activity
Hill hold share is 40% and contested share 57%. Once in the ring, bots mostly hover. If players do the same, consider rewarding movement (a smaller ring, or points for kills inside it).

### 9. Join screen button hint
The empty join screen says "Y / A / X / B JOIN". Four mixed glyphs with no controller context is confusing. The title "NO PLAYERS CONNECTED" says "connected" where the action is "join".
- **Do:** show only the glyph set for the detected device, or say "PRESS ANY BUTTON TO JOIN".

## Priority 3: needs more data

- **Only `TestShip` was flown in the batches.** Aries and Draco, both retuned on 11 Nov, were barely used. Run a batch with a ship pool before drawing balance conclusions.
- **KOTH slot 2 won 0 of 9 games; slot 1 won 5 of 9.** The sample is too small to call (ranges overlap), but check spawn positions on `BlackglassReach_KOTH` before it becomes a complaint.
- **Frame rate in the Editor was 41–49 FPS** in a 4-ship KOTH match (menus 200+). The harness logged a ~300 ms spike in every run. Profile it in a build, not the Editor, before acting.
- **Rock-and-wall collisions** were not examined.

## Things that looked good

- The KOTH HUD is clear: score timer, "HOLDING" tag, hill ring, minimap, banner announcement, all readable at a glance.
- The main menu is clean and the title is memorable.
- Both modes run to completion with the shipped bot graphs. KOTH finished all 10 runs with a real hill cycle (4.4 hills visited per match on average).

## Housekeeping

- The Editor build profile was switched to **WindowsDev Mono** for the harness (you approved leaving it there). Switch back to STEAM Playtest before making a Steam build.
- The editor lock file was released.
- Memory note added: stale Utility AI import symptoms and fix.
