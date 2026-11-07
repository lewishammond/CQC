# Match Results

The full-screen results shown after a match. It plays these screens in order, skipping any the report has no data for:

1. **Match scores:** a drumroll lands on the winner, then the rest of the field fills in.
2. **Match highlights:** award cards, with team MVPs first.
3. **Playlist standings:** points land, rows overtake, the leader gets a tag and the closest race gets a rivalry line.
4. **Champion:** only after a playlist's last match.
5. **Up next:** the next match, with the rest of the playlist beneath it.

The screen only presents results; it reads a `MatchResultsReport` and does nothing else. Gameplay builds the report through the
interfaces below, and the debug scene builds it from mock data.

| Assembly | Folder | Contents |
| --- | --- | --- |
| `CQC.Game.MatchResults` | `Assets/Scripts/Game/MatchResults` | Data model and interfaces. No UI. |
| `CQC.Game.UI.MatchResults` | here | `MatchResultsScreen` and the uGUI it builds in code. |
| `CQC.Game.UI.MatchResults.Debug` | `Debug/` | Mock and live sources, debug driver, menu items. Editor only. |

## Triggering it

### From the Editor

- **On its own:** open `Assets/Scenes/Devs/MatchResultsDebug.unity` and press Play. It replays mock results; the keys are
  listed below.
- **Over a running match:** use **CQC > Debug > Show Match Results (Additive)** during Play Mode. This loads the debug scene
  on top of the game. **CQC > Debug > Hide Match Results** unloads it.

Keys in the debug scene:

| Key | Action |
| --- | --- |
| R | Replay |
| N | Next match in the mock playlist (wraps to a new playlist after the last) |
| M | Next game mode |
| 1–4 | Player count |
| D | Toggle a drawn result |
| P | Toggle playlist (off shows the match scores and highlights only) |
| L | Toggle the live-scoreboard source on or off |
| Enter / A | Skip to the next screen (the in-game skip button) |

### From code

Put a `MatchResultsScreen` in the scene, assign its juice asset (`Assets/Data/MatchResults/MatchResultsJuice.asset`), and
await it with a report:

```csharp
[SerializeField] private MatchResultsScreen resultsScreen;
[SerializeField] private GameObject[] hudRoots; // faded out while the results show

async Awaitable ShowResultsAsync(IMatchResultsSource source, CancellationToken token)
{
    if (source.TryGetReport(out var report))
        await resultsScreen.PlayAsync(report, hudRoots, token);
    // The screen has closed and the HUD is back; load the next match or return to the menu.
}
```

- `PlayAsync` returns once the screen has closed.
- Cancelling the token tears the screen down at once.
- `IsPlaying` says whether it's showing.
- `Skip()` jumps to the next screen.
- The `RowShown` and `Climax` events are hooks for audio or other reactions.

Skip input: assign `skipAction` (the `UI/Submit` reference from `Assets/CQC.inputactions`), `glyphCatalog`
(`Assets/Data/UI/InputGlyphCatalog.asset`) and `skipPromptText` (`UI` table, `MatchResults.SkipPrompt`). Any device
pressing the action skips. Leave `skipAction` empty to disable the skip input and the prompt.

## The report

`MatchResultsReport` (in `IMatchResultsSource.cs`) is a plain data object. Only `Result` is required; any other field left
null or empty skips its screen.

| Field | Type | Shows |
| --- | --- | --- |
| `ModeName`, `ThemeColor`, `ModeIcon` | | Title plate and accents. Take them from the `GameModeDescription`. |
| `Result` | `IMatchResult` | Match scores. Required, with at least one entry. |
| `Awards` | `IReadOnlyList<IMatchAward>` | Highlight cards (up to 4). |
| `Standings` | `IPlaylistStandings` | Playlist standings, and the champion when `IsComplete`. Null outside a playlist. |
| `NextMatch` | `INextMatchPreview` | Up next. Ignored after the playlist's last match. |
| `LaterMatches` | `IReadOnlyList<INextMatchPreview>` | Smaller thumbnails for the matches after `NextMatch`. |
| `ChampionHighlights` | `IReadOnlyList<IMatchAward>` | "Best match" line under each champion, matched by pilot id. |

## Interfaces to implement

Each interface comes with a standard implementation, so a real integration usually only needs a source and stats.

### `IMatchResultsSource`

```csharp
bool TryGetReport(out MatchResultsReport report);
```

This is where gameplay hands over its data. `LiveScoreboardResultsSource` (in `Debug/`) shows the minimum: it reads the
running `MatchRunner`'s scoreboard and fills in only `Result`. A real source would also keep the playlist standings and
add awards and the next match.

### `IMatchResult` / `IMatchResultEntry`

The ranked match scores. You don't normally implement these:

- **From the scoreboard:** call `ScoreboardResults.Create(scoreboard, description.ScoreFormat, participants, isOut, tiebreak, ships)`.
  It ranks by the mode's `MatchScoreFormat` (lower is better for `FinishTime`), lets entries tie, and treats `ITeam`
  participants as teams.
- **From your own numbers:** build `new MatchResult(format, entries)` from `MatchResultEntry`s.

`ResultPilot` carries a pilot's id, callsign, colour and ship sprite. Use `ResultPilot.From(player, shipSprite)`. Ids must
stay the same across a playlist, because standings, awards and highlights match pilots by id.

### `IPlaylistStandings` / `IPlaylistScoring`

Keep one `PlaylistStandings` for the whole playlist and call `Record(result)` after each match. It works out totals, previous
order, per-match placements and wins, which the screen needs for its animations.

Scoring is pluggable: pass an `IPlaylistScoring` to the constructor. The default is `PlacementPoints` (10/6/4/2). In team
matches every member of a team gets the team's points.

### `IMatchStats` and per-mode awards

Awards are data, not code:

- **Authoring:** each `MatchAwardDefinition` asset (`Assets/Data/GameModes/Awards/`) names:
  - a **stat id**, e.g. `kills`
  - whether the highest or lowest value wins
  - how the value is formatted
  - an optional threshold
  - its title and detail strings (`Content` table, `Award.<Name>.Title` / `.Detail`)
- **Assigning:** each `GameModeDescription` lists its `Awards` in priority order, and team modes can set a `TeamMvpAward`.
- **New award:** create a definition asset, add its strings, add it to the modes that use it, and record its stat in
  gameplay. No code changes are needed.

Gameplay records per-pilot stats and exposes them through:

```csharp
public interface IMatchStats
{
    // False when the stat wasn't recorded for this pilot; they can't win awards ranked by it.
    bool TryGetStat(string statId, int pilotId, out float value);
}
```

Then hand out the awards with:

```csharp
report.Awards = MatchAwardPicker.Pick(result, description.Awards, description.TeamMvpAward, stats, maxAwards: 4);
```

The picker:

- gives team MVPs first
- skips ties and awards nobody qualifies for
- prefers pilots without an award yet
- never shows the same stat twice for one pilot

To skip the picker, return your own `IMatchAward`s (`MatchAward`, or `TeamMvpAward` for a team-coloured card).

Stat ids used by the shipped awards: `kills`, `killStreak`, `accuracy`, `survivalTime`, `lapTime`, `topSpeed`, `hitsTaken`,
`zoneHoldTime`, `zoneSteals`, `zoneTime`, `lootGrabbed`, `lootStolen`, `flagCarryTime`, `flagReturns`, `checkpoints`, `captures`.
`MatchStatsRecorder` records `kills`, `deaths`, `killStreak`, `survivalTime` and the King of the Hill stats: `zoneTime` (total
seconds inside a hill your side held), `zoneHoldTime` (longest unbroken stretch of it) and `zoneSteals` (took the hill
straight from another scorer).
Store times in seconds and accuracy as 0–100.

### `INextMatchPreview`

The next match's mode name, icon, theme colour, map name and map preview. Use `NextMatchPreview`. Fill `LaterMatches` the
same way, in playlist order. When the map is picked at random, leave `MapName` empty and `MapPreview` null; the card then
shows the mode icon.

### `PlaylistInsights`

Helpers the screen uses for the leader tag (`Leader(standings)`: open, match point or uncatchable) and the rivalry line
(`TryGetRivalry`). Nothing to implement; they read `IPlaylistStandings`.

## Tuning

Every timing, size and toggle lives on `MatchResultsJuice`. The Look, Winner, Awards, Next Match, Champion, Confetti and
Skip sections cover most of what you'd want to change. The screen follows `.claude/skills/cqc-ui-style`.

## Tests

`Assets/Tests/EditMode/MatchResults` covers ranking, scoreboard conversion, standings, the award picker and the playlist
insights:

```text
unity test . --mode EditMode
```
