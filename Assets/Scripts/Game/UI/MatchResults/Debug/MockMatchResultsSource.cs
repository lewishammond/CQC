using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Localization;
using CQC.Game.MatchResults;
using CQC.Game.UI.Palette;
using Game.Player;
using Unity.PlatformToolkit;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem.Users;
using UnityEngine.Localization;

namespace CQC.Game.UI.MatchResults.Debug
{
    /// <summary>
    /// Mock results for the results screen while modes don't score for real yet. Each mock match fills a real
    /// <see cref="IntScoreboard"/> or <see cref="FloatScoreboard"/> and goes through <see cref="ScoreboardResults"/>, the
    /// same path a real match takes. Matches build up a mock playlist so the standings have history. Awards come from
    /// each mode's authored <see cref="MatchAwardDefinition"/>s, judged on mock stats by <see cref="MatchAwardPicker"/>.
    /// </summary>
    [NoAutoStaticsCleanup] // Immutable lookup data only.
    public sealed class MockMatchResultsSource : MonoBehaviour, IMatchResultsSource
    {
        [SerializeField, Tooltip("Finds each mode's implementation; modes with the Teams Required rule get team results.")]
        private GameModeImplementationRegistry implementationRegistry;
        [SerializeField, Tooltip("Modes the mock playlist cycles through; ones that can't take the player count are skipped.")]
        private GameModeDescription[] modes = Array.Empty<GameModeDescription>();
        [SerializeField, Range(1, 4)] private int playerCount = 4;
        [SerializeField] private string[] callsigns = { "ACE", "ZAP", "MAX", "POO" };
        [SerializeField, Tooltip("Bots joining the pilots in free-for-all modes, marked as bots on the results.")]
        [Range(0, 4)] private int botCount = 1;
        [SerializeField] private string[] botCallsigns = { "NOVA", "BYTE", "COG", "VOLT" };
        [SerializeField, Tooltip("Matches in the mock playlist.")]
        [Min(1)] private int playlistLength = 4;
        [SerializeField, Tooltip("Show playlist standings after the match scores.")]
        private bool inPlaylist = true;
        [SerializeField, Tooltip("Top two tie, to check draws.")]
        private bool forceDraw;
        [SerializeField] private int seed = 7;
        [SerializeField, Tooltip("Ship previews handed to the mock pilots in turn (the real game loads each player's own).")]
        private Sprite[] shipSprites = Array.Empty<Sprite>();
        [SerializeField, Tooltip("Highlight award cards after the match scores, on top of any team MVPs (4 cards at most).")]
        [Range(0, 4)] private int awardCount = 3;
        [SerializeField, Tooltip("Team names in team order. Edit the text in the UI string table.")]
        private LocalizedString[] teamNames =
        {
            new(TextTables.UI, "Team.Blue"),
            new(TextTables.UI, "Team.Red"),
        };

        private static readonly Color[] s_TeamColors = { Superficial35Palette.Blue, Superficial35Palette.Red };

        private readonly List<(GameModeDescription Mode, IMatchResult Result, IReadOnlyList<IMatchAward> Awards)> m_History = new();
        private readonly List<MockPlayer> m_Players = new();
        private readonly List<BotScoreable> m_Bots = new();
        private static readonly Color[] s_BotColors =
            { Superficial35Palette.Lime, Superficial35Palette.Gold, Superficial35Palette.Petal, Superficial35Palette.Green };
        private int m_ModeIndex = -1;
        private int m_MatchSeed;

        public GameModeDescription CurrentMode => m_History.Count > 0 ? m_History[^1].Mode : null;
        public int PlayerCount => playerCount;
        public int MatchNumber => m_History.Count;

        public bool TryGetReport(out MatchResultsReport report)
        {
            if (m_History.Count == 0)
                NextMatch();
            if (m_History.Count == 0)
            {
                report = null;
                return false;
            }

            var (mode, result, awards) = m_History[^1];
            var standings = inPlaylist ? BuildStandings() : null;
            report = new MatchResultsReport
            {
                ModeName = mode.Name,
                ThemeColor = mode.ThemeColor,
                ModeIcon = mode.Icon,
                Result = result,
                Standings = standings,
                Awards = awards,
                NextMatch = standings != null && !standings.IsComplete ? PreviewMatch(FindNextModeIndex(), 0) : null,
                LaterMatches = standings != null && !standings.IsComplete ? PreviewLaterMatches(standings) : null,
                ChampionHighlights = standings != null && standings.IsComplete ? ChampionHighlights(standings) : null,
            };
            return true;
        }

        /// <summary>Plays the next mock match of the playlist, starting a new playlist after the last.</summary>
        public void NextMatch()
        {
            if (m_History.Count >= playlistLength)
                m_History.Clear();
            var mode = NextSupportedMode();
            if (mode == null)
                return;
            m_MatchSeed++;
            m_History.Add(Generate(mode));
        }

        /// <summary>Re-rolls the current match with the next mode.</summary>
        public void NextMode()
        {
            if (m_History.Count == 0)
            {
                NextMatch();
                return;
            }
            var mode = NextSupportedMode();
            if (mode != null)
                m_History[^1] = Generate(mode);
        }

        public void SetPlayerCount(int count)
        {
            playerCount = Mathf.Clamp(count, 1, 4);
            Restart();
        }

        public void ToggleDraw()
        {
            forceDraw = !forceDraw;
            Reroll();
        }

        public void TogglePlaylist() => inPlaylist = !inPlaylist;

        public void Restart()
        {
            m_History.Clear();
            m_ModeIndex = -1;
            NextMatch();
        }

        private void Reroll()
        {
            if (m_History.Count == 0)
                NextMatch();
            else
                m_History[^1] = Generate(m_History[^1].Mode);
        }

        private PlaylistStandings BuildStandings()
        {
            var standings = new PlaylistStandings(playlistLength);
            foreach (var match in m_History)
                standings.Record(match.Result);
            return standings;
        }

        private GameModeDescription NextSupportedMode()
        {
            int index = FindNextModeIndex();
            if (index < 0)
                return null;
            m_ModeIndex = index;
            return modes[index];
        }

        // The mode the next match will use, without moving on to it; -1 with no modes.
        private int FindNextModeIndex() => FindModeIndexAfter(m_ModeIndex);

        // The supported mode after modes[from] in the cycle; -1 with no modes.
        private int FindModeIndexAfter(int from)
        {
            if (modes == null || modes.Length == 0)
                return -1;
            for (int step = 1; step <= modes.Length; step++)
            {
                int index = (from + step) % modes.Length;
                if (modes[index] != null && Supports(modes[index]))
                    return index;
            }
            // Nothing fits the player count; show the next mode anyway.
            return (from + 1) % modes.Length;
        }

        // The matches after the next one, following the same mode cycle the mock plays.
        private IReadOnlyList<INextMatchPreview> PreviewLaterMatches(IPlaylistStandings standings)
        {
            var later = new List<INextMatchPreview>();
            int index = FindNextModeIndex();
            for (int match = standings.MatchesPlayed + 2; match <= standings.MatchCount && index >= 0; match++)
            {
                index = FindModeIndexAfter(index);
                var preview = PreviewMatch(index, later.Count + 1);
                if (preview != null)
                    later.Add(preview);
            }
            return later;
        }

        // A mock preview of modes[index] on one of its maps, picked by salt. Modes with no maps assigned yet borrow
        // one from the other modes, so the preview always shows a map.
        private INextMatchPreview PreviewMatch(int index, int salt)
        {
            if (index < 0 || modes[index] == null)
                return null;
            var mode = modes[index];
            var choices = new List<MapChoice>();
            mode.GetMapChoices(choices);
            if (choices.Count == 0)
            {
                var borrowed = new List<MapChoice>();
                foreach (var other in modes)
                {
                    if (other == null)
                        continue;
                    other.GetMapChoices(borrowed);
                    foreach (var choice in borrowed)
                    {
                        if (!choices.Exists(c => c.Map == choice.Map))
                            choices.Add(choice);
                    }
                }
            }
            string mapName = string.Empty;
            Sprite preview = null;
            if (choices.Count > 0)
            {
                var choice = choices[new System.Random(seed + m_MatchSeed + salt * 131).Next(choices.Count)];
                mapName = choice.Map.DisplayName;
                preview = choice.Variants.Count > 0 && choice.Variants[0].Preview != null
                    ? choice.Variants[0].Preview
                    : choice.Map.Preview;
            }
            return new NextMatchPreview(mode.Name, mode.Icon, mode.ThemeColor, mapName, preview);
        }

        // Each champion's best match of the playlist: their best placement, earliest first.
        private IReadOnlyList<IMatchAward> ChampionHighlights(IPlaylistStandings standings)
        {
            var highlights = new List<IMatchAward>();
            foreach (var row in standings.Rows)
            {
                if (row.Placement != 1)
                    break;
                GameModeDescription bestMode = null;
                IMatchResult bestResult = null;
                IMatchResultEntry bestEntry = null;
                foreach (var (mode, result, _) in m_History)
                {
                    foreach (var entry in result.Entries)
                    {
                        if (!HasPilot(entry, row.Pilot.Id) || (bestEntry != null && entry.Placement >= bestEntry.Placement))
                            continue;
                        bestMode = mode;
                        bestResult = result;
                        bestEntry = entry;
                    }
                }
                if (bestEntry == null)
                    continue;
                string detail = TextTables.Ui("MatchResults.Champion.BestMatchDetail", bestMode.Name,
                    ScoreText.Format(bestResult.Format, bestEntry.Value, bestEntry.IsOut), ScoreText.Unit(bestResult.Format));
                highlights.Add(new MatchAward(TextTables.Ui("MatchResults.Champion.BestMatch"), row.Pilot, detail));
            }
            return highlights;
        }

        private static bool HasPilot(IMatchResultEntry entry, int pilotId)
        {
            foreach (var pilot in entry.Pilots)
            {
                if (pilot.Id == pilotId)
                    return true;
            }
            return false;
        }

        private bool IsTeamMode(GameModeDescription mode) =>
            implementationRegistry != null && implementationRegistry.UsesTeams(mode);

        private bool Supports(GameModeDescription mode)
        {
            bool team = IsTeamMode(mode);
            return playerCount >= mode.MinPlayers && playerCount <= mode.MaxPlayers && (!team || playerCount >= 2);
        }

        // ---- Generation ----------------------------------------------------------------------------------------------

        private (GameModeDescription, IMatchResult, IReadOnlyList<IMatchAward>) Generate(GameModeDescription mode)
        {
            var random = new System.Random(seed * 7919 + m_MatchSeed * 31 + m_ModeIndex);
            EnsurePlayers();
            var format = mode.ScoreFormat;
            bool team = IsTeamMode(mode) && playerCount >= 2;

            var participants = new List<IScoreable>();
            if (team)
            {
                for (int t = 0; t < 2; t++)
                {
                    var members = new List<IPlayer>();
                    for (int i = t; i < playerCount; i += 2)
                        members.Add(m_Players[i]);
                    string teamName = teamNames != null && t < teamNames.Length ? teamNames[t].Resolve() : string.Empty;
                    participants.Add(new MockTeam(teamName, s_TeamColors[t], members));
                }
            }
            else
            {
                for (int i = 0; i < playerCount; i++)
                    participants.Add(m_Players[i]);
                EnsureBots();
                participants.AddRange(m_Bots);
            }

            var values = new float[participants.Count];
            var survived = new float[participants.Count];
            var noScore = new bool[participants.Count];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = Roll(format, random, out noScore[i]);
                survived[i] = (float)random.NextDouble() * 180f;
            }
            if (format == MatchScoreFormat.Lives)
            {
                // One survivor with lives left; everyone else ran out and ranks by how long they lasted.
                int survivor = random.Next(values.Length);
                for (int i = 0; i < values.Length; i++)
                    values[i] = i == survivor ? random.Next(1, 4) : 0f;
            }
            if (forceDraw && values.Length > 1)
            {
                int top = BestIndex(format, values, noScore, -1);
                int second = BestIndex(format, values, noScore, top);
                values[second] = values[top];
                noScore[second] = noScore[top];
                survived[second] = survived[top];
            }

            IScoreboard scoreboard = UsesWholeNumbers(format) ? new IntScoreboard() : new FloatScoreboard();
            var isOut = new Dictionary<IScoreable, bool>();
            var tiebreak = new Dictionary<IScoreable, float>();
            for (int i = 0; i < participants.Count; i++)
            {
                var participant = participants[i];
                isOut[participant] = format == MatchScoreFormat.Lives && values[i] <= 0f;
                tiebreak[participant] = format == MatchScoreFormat.Lives ? survived[i] : 0f;
                // Nobody who never scored is on a scoreboard, just as in a real match.
                if (noScore[i])
                    continue;
                if (scoreboard is IntScoreboard ints)
                    ints.Add(participant, Mathf.RoundToInt(values[i]));
                else if (scoreboard is FloatScoreboard floats)
                    floats.Add(participant, values[i]);
            }

            var result = ScoreboardResults.Create(scoreboard, format, participants, p => isOut[p], p => tiebreak[p],
                p => p is MockPlayer mock ? mock.Ship : null);
            return (mode, result, GenerateAwards(mode, result, random));
        }

        // The mode's own authored awards (and team MVP), judged on rolled stats.
        private IReadOnlyList<IMatchAward> GenerateAwards(GameModeDescription mode, IMatchResult result, System.Random random)
        {
            var stats = new MockMatchStats(random);
            foreach (var award in mode.Awards)
                stats.Roll(award, m_Players);
            stats.Roll(mode.TeamMvpAward, m_Players);
            int teams = result.IsTeamResult && mode.TeamMvpAward != null ? result.Entries.Count : 0;
            return MatchAwardPicker.Pick(result, mode.Awards, mode.TeamMvpAward, stats, Mathf.Min(4, awardCount + teams));
        }

        private static float Roll(MatchScoreFormat format, System.Random random, out bool noScore)
        {
            noScore = false;
            switch (format)
            {
                case MatchScoreFormat.Kills:
                {
                    int kills = random.Next(0, 16);
                    noScore = kills == 0;
                    return kills;
                }
                case MatchScoreFormat.Captures:
                {
                    int captures = random.Next(0, 6);
                    noScore = captures == 0;
                    return captures;
                }
                case MatchScoreFormat.ZoneTime:
                    return 5f + (float)random.NextDouble() * 140f;
                case MatchScoreFormat.Loot:
                    return random.Next(0, 61) * 50;
                case MatchScoreFormat.FinishTime:
                    // Now and then someone doesn't finish: no time on the scoreboard.
                    noScore = random.NextDouble() < 0.2;
                    return 55f + (float)random.NextDouble() * 65f;
                case MatchScoreFormat.Distance:
                    return 300f + (float)random.NextDouble() * 2700f;
                default:
                    return 0f;
            }
        }

        private static bool UsesWholeNumbers(MatchScoreFormat format)
            => format is MatchScoreFormat.Kills or MatchScoreFormat.Captures or MatchScoreFormat.Loot or MatchScoreFormat.Lives;

        private static int BestIndex(MatchScoreFormat format, float[] values, bool[] noScore, int skip)
        {
            int best = -1;
            for (int i = 0; i < values.Length; i++)
            {
                if (i == skip)
                    continue;
                if (best < 0)
                {
                    best = i;
                    continue;
                }
                bool better = format == MatchScoreFormat.FinishTime
                    ? !noScore[i] && (noScore[best] || values[i] < values[best])
                    : values[i] > values[best];
                if (better)
                    best = i;
            }
            return best;
        }

        // The same bots every match, as a real roster keeps them, so their standings carry over.
        private void EnsureBots()
        {
            if (m_Bots.Count == botCount)
                return;
            m_Bots.Clear();
            for (int slot = 0; slot < botCount; slot++)
            {
                string callsign = botCallsigns != null && slot < botCallsigns.Length ? botCallsigns[slot] : string.Empty;
                m_Bots.Add(new BotScoreable(callsign, s_BotColors[slot % s_BotColors.Length], slot));
            }
        }

        private void EnsurePlayers()
        {
            if (m_Players.Count == playerCount)
                return;
            m_Players.Clear();
            for (int id = 1; id <= playerCount; id++)
            {
                m_Players.Add(new MockPlayer(id)
                {
                    PilotName = callsigns != null && callsigns.Length >= id ? callsigns[id - 1] : string.Empty,
                    Ship = shipSprites != null && shipSprites.Length > 0 ? shipSprites[(id - 1) % shipSprites.Length] : null,
                });
            }
        }

        private void OnValidate()
        {
            if (Application.isPlaying && isActiveAndEnabled)
                Reroll();
        }

        // Stand-in pilots compare by identity, as real players compare by input user.
        private sealed class MockPlayer : IPlayer
        {
            public MockPlayer(int playerID)
            {
                PlayerID = playerID;
                PlayerColor = PlayerColors.ForId(playerID);
            }

            public event Action PlayerInfoUpdated;
            public int PlayerID { get; private set; }
            public InputUser InputUser => default;
            public IAccount Account => null;
            public string PilotName { get; set; }
            public Color PlayerColor { get; set; }
            public GameObject SpawnedShip { get; set; }
            public CQC.Game.ShipDefinition.IShipDefinition SelectedShip { get; set; }
            public Sprite Ship { get; set; }

            void IPlayer.SetPlayerID(int playerID)
            {
                PlayerID = playerID;
                PlayerInfoUpdated?.Invoke();
            }
        }

        // Random stats for every stat a mode's awards rank by, in a range that suits each award's format.
        private sealed class MockMatchStats : IMatchStats
        {
            private readonly Dictionary<(string, int), float> m_Values = new();
            private readonly System.Random m_Random;

            public MockMatchStats(System.Random random) => m_Random = random;

            public void Roll(MatchAwardDefinition award, IReadOnlyList<MockPlayer> pilots)
            {
                if (award == null || string.IsNullOrEmpty(award.StatId))
                    return;
                foreach (var pilot in pilots)
                {
                    var key = (award.StatId, pilot.PlayerID);
                    // Now and then a stat isn't recorded for someone, as when a pilot never picks up the flag.
                    if (m_Values.ContainsKey(key) || m_Random.NextDouble() < 0.1)
                        continue;
                    m_Values[key] = award.ValueFormat switch
                    {
                        MatchAwardValueFormat.Duration => 15f + (float)m_Random.NextDouble() * 165f,
                        MatchAwardValueFormat.PreciseTime => 40f + (float)m_Random.NextDouble() * 55f,
                        MatchAwardValueFormat.Percent => m_Random.Next(30, 96),
                        _ => m_Random.Next(0, 21),
                    };
                }
            }

            public bool TryGetStat(string statId, int pilotId, out float value)
                => m_Values.TryGetValue((statId, pilotId), out value);
        }

        private sealed class MockTeam : ITeam
        {
            public MockTeam(string name, Color color, IReadOnlyList<IPlayer> members)
            {
                DisplayName = name;
                DisplayColor = color;
                Members = members;
            }

            public string DisplayName { get; }
            public Color DisplayColor { get; }
            public IReadOnlyList<IScoreable> Members { get; }
        }
    }
}
