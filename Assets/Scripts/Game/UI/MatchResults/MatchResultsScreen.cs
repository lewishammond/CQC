using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using CQC.Game.Background;
using CQC.Game.Localization;
using CQC.Game.MatchResults;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.MatchIntro;
using CQC.Game.UI.Palette;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Localization;

namespace CQC.Game.UI.MatchResults
{
    /// <summary>The moments of the results reveal that listeners can react to.</summary>
    public enum MatchResultsBeat
    {
        Row,
        DrumrollStep,
        Climax,
        Points,
        PlaceChange,
    }

    /// <summary>
    /// Plays the full-screen results after a match, on one beat grid: the match scores (last place first, a drumroll
    /// through the contenders, then the winner), the match's award cards, then, in a playlist, the running standings (points land, rows overtake each other, the leader
    /// or champion is crowned). It's presentation only: it reads a <see cref="MatchResultsReport"/> and hands back.
    /// Any player pressing <c>skipAction</c> (or a call to <see cref="Skip"/>) jumps to the next screen.
    /// </summary>
    public sealed class MatchResultsScreen : MonoBehaviour
    {
        [SerializeField, Tooltip("Timings and look. Empty uses the built-in defaults.")]
        private MatchResultsJuice juice;

        [Header("Skip")]
        [SerializeField, Tooltip("Pressing this on any device skips to the next screen. Empty leaves only Skip().")]
        private InputActionReference skipAction;
        [SerializeField, Tooltip("Glyphs for the skip prompt. Empty hides the prompt.")]
        private InputGlyphCatalog glyphCatalog;
        [SerializeField, Tooltip("The prompt in the bottom bar. [input] becomes the button's glyphs.")]
        private LocalizedString skipPromptText = new();

        /// <summary>A beat of the results reveal landed, for feedback listeners (sound, haptics).</summary>
        public event Action<MatchResultsBeat> Beat;

        [Header("Events")]
        [SerializeField] private UnityEvent rowShown = new();
        [SerializeField] private UnityEvent climax = new();

        private readonly List<CanvasGroup> m_HudGroups = new();
        private readonly List<SpaceBackground> m_Backgrounds = new();
        private readonly List<ResultRow> m_RowByPrevious = new();
        private readonly List<(string Name, Color Color)> m_Contenders = new();
        private readonly List<IPlaylistStanding> m_Champions = new();
        private MatchResultsJuice m_Juice;
        private MatchResultsOverlay m_Overlay;
        private bool m_OwnsJuice;
        private float m_Clock;
        private float m_ArenaDim;
        private CancellationTokenSource m_PhaseSkip;
        private float m_SkipReadyAt;
        private bool m_EnabledSkipAction;

        public bool IsPlaying { get; private set; }

        public MatchResultsJuice Juice
        {
            get => juice;
            set => juice = value;
        }

        public UnityEvent RowShown => rowShown;
        public UnityEvent Climax => climax;

        /// <summary>
        /// Ends the current screen (match scores, highlights, standings, champion, up next) and starts the next one,
        /// or closes after the last. Ignored for <see cref="MatchResultsJuice.skipGrace"/> after opening or skipping.
        /// </summary>
        public void Skip()
        {
            if (!IsPlaying || m_PhaseSkip == null || m_PhaseSkip.IsCancellationRequested || Elapsed < m_SkipReadyAt)
                return;
            m_Overlay.PulseSkipPrompt();
            m_PhaseSkip.Cancel();
        }

        /// <summary>
        /// Plays the whole screen and closes it. <paramref name="hudRoots"/> (optional) fade out while it shows.
        /// </summary>
        public async Awaitable PlayAsync(MatchResultsReport report, IReadOnlyList<GameObject> hudRoots,
            CancellationToken cancellationToken)
        {
            if (report?.Result == null || report.Result.Entries.Count == 0)
                throw new ArgumentException("The report needs a result with at least one entry.", nameof(report));

            IsPlaying = true;
            try
            {
                Setup(report, hudRoots);
                var j = m_Juice;
                m_Clock = Time.unscaledTime;
                m_Overlay.ShowBackdrop();
                if (j.arenaReacts)
                    DOTween.To(() => m_ArenaDim, SetArenaDim, j.arenaDim, j.partIn * 2f).SetId(this).SetUpdate(true);

                float next = MatchIntroTiming.OnGrid(j.beat * 0.25f, j.beat);
                await WaitUntilAsync(next, cancellationToken);
                float subtitleAt = m_Overlay.PlayTitle(report.ModeName, report.ModeIcon, MatchSubtitle(report.Standings));
                next = MatchIntroTiming.OnGrid(next + subtitleAt + j.partIn, j.beat);

                m_SkipReadyAt = j.skipGrace;
                DOVirtual.DelayedCall(j.skipPromptDelay, () => m_Overlay.ShowSkipPrompt(true), ignoreTimeScale: true).SetId(this);
                next = await PlayPhaseAsync(PlayMatchAsync, report, next, cancellationToken);
                if (report.Awards != null && report.Awards.Count > 0)
                    next = await PlayPhaseAsync(PlayAwardsAsync, report, next, cancellationToken);
                if (report.Standings != null && report.Standings.Rows.Count > 0)
                    next = await PlayPhaseAsync(PlayStandingsAsync, report, next, cancellationToken);
                if (report.Standings != null && report.Standings.IsComplete && report.Standings.Rows.Count > 0)
                    next = await PlayPhaseAsync(PlayChampionAsync, report, next, cancellationToken);
                if (report.NextMatch != null && report.Standings != null && !report.Standings.IsComplete)
                    next = await PlayPhaseAsync(PlayNextMatchAsync, report, next, cancellationToken);

                await WaitUntilAsync(next, cancellationToken);
                float close = m_Overlay.Close();
                foreach (var group in m_HudGroups)
                {
                    if (group != null)
                        group.DOFade(1f, j.hudFade).SetEase(Ease.OutCubic).SetId(this).SetUpdate(true);
                }
                DOTween.To(() => m_ArenaDim, SetArenaDim, 0f, close).SetId(this).SetUpdate(true);
                await WaitUntilAsync(next + Mathf.Max(close, j.hudFade), cancellationToken);
            }
            finally
            {
                Teardown();
                IsPlaying = false;
            }
        }

        // ---- Skip ----------------------------------------------------------------------------------------------------

        // Runs one screen. A skip cancels it: every animation lands where it was heading and the next screen starts
        // straight away, on the grid. Returns when the next screen should start.
        private async Awaitable<float> PlayPhaseAsync(Func<MatchResultsReport, float, CancellationToken, Awaitable<float>> phase,
            MatchResultsReport report, float next, CancellationToken cancellationToken)
        {
            m_PhaseSkip = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            try
            {
                return await phase(report, next, m_PhaseSkip.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                DOTween.Complete(this, true);
                m_Overlay.CompleteAnimations();
                m_SkipReadyAt = Elapsed + m_Juice.skipGrace;
                return MatchIntroTiming.OnGrid(Elapsed, m_Juice.beat * 0.25f);
            }
            finally
            {
                m_PhaseSkip.Dispose();
                m_PhaseSkip = null;
            }
        }

        private void BindSkip()
        {
            if (glyphCatalog != null && skipAction != null)
            {
                var prompt = m_Overlay.BuildSkipPrompt();
                prompt.gameObject.AddComponent<GenericInputGlyphText>()
                    .Configure(prompt, glyphCatalog, skipPromptText, skipAction, InputGlyphSet.None, followLastUsed: true);
            }

            var action = skipAction != null ? skipAction.action : null;
            if (action == null)
                return;
            action.performed += OnSkipPerformed;
            m_EnabledSkipAction = !action.enabled;
            if (m_EnabledSkipAction)
                action.Enable();
        }

        private void UnbindSkip()
        {
            var action = skipAction != null ? skipAction.action : null;
            if (action == null)
                return;
            action.performed -= OnSkipPerformed;
            if (m_EnabledSkipAction)
                action.Disable();
            m_EnabledSkipAction = false;
        }

        private void OnSkipPerformed(InputAction.CallbackContext context) => Skip();

        // ---- Match ---------------------------------------------------------------------------------------------------

        private async Awaitable<float> PlayMatchAsync(MatchResultsReport report, float next, CancellationToken token)
        {
            var j = m_Juice;
            float quarter = j.beat * 0.25f;
            var result = report.Result;
            int count = Mathf.Min(result.Entries.Count, m_Overlay.RowCapacity);
            string unit = ScoreText.Unit(result.Format);
            m_Overlay.LayOutRows(count, unit);

            int winners = 0;
            for (int i = 0; i < count; i++)
            {
                var entry = result.Entries[i];
                if (entry.Placement == 1)
                    winners++;
                var row = m_Overlay.Row(i);
                row.Bind(ScoreText.Place(entry.Placement), entry.Name.ToUpperForLocale(), Members(entry), entry.Color,
                    entry.IsTeam ? null : entry.Pilots[0].Ship, unit, ScoreText.CountUp(result.Format, entry.Value, entry.IsOut, j.countUpFrames), 0f,
                    MatchResult.BarFill(result, entry), !entry.IsTeam && entry.Pilots[0].IsBot);
                row.SetHome(m_Overlay.SlotY(i));
            }

            // The winner comes first, before any other place gives them away: the drumroll cycles every callsign and
            // lands on theirs, then the rest of the field fills in beneath from second place down.
            bool isClimax = report.Standings == null || !report.Standings.IsComplete;
            bool draw = MatchResult.IsDraw(result);
            if (!draw)
            {
                m_Contenders.Clear();
                for (int i = 0; i < count; i++)
                    m_Contenders.Add((result.Entries[i].Name, result.Entries[i].Color));
                next = await DrumrollAsync(MatchIntroTiming.OnGrid(next, j.beat), token);
            }
            await WaitUntilAsync(next, token);
            var winner = MatchResult.WinnerOf(result);
            string banner = draw
                ? TextTables.Ui("MatchResults.Banner.Draw")
                : TextTables.Ui("MatchResults.Banner.Wins", winner.Name);
            float length = PlayBanner(banner, draw ? m_Overlay.Theme : winner.Color, isClimax);
            for (int i = 0; i < winners; i++)
            {
                var row = m_Overlay.Row(i);
                var seq = DOTween.Sequence().SetId(this).SetUpdate(true);
                seq.Insert(0f, row.Enter());
                seq.Insert(0f, row.Slam(isClimax ? j.accentScale : j.rowSettleScale));
                seq.Insert(0f, row.Highlight());
                seq.Insert(j.partIn * 0.5f, row.Count());
            }

            float settled = next + Mathf.Max(length, j.countUp);
            next = MatchIntroTiming.OnGrid(next + j.partIn + j.fieldDelayBeats * j.beat, j.beat);
            for (int i = winners; i < count; i++)
            {
                await WaitUntilAsync(next, token);
                RevealRow(m_Overlay.Row(i));
                next += quarter * j.rowRevealQuarters;
            }
            float end = Mathf.Max(settled, next + j.countUp);
            return MatchIntroTiming.OnGrid(end + j.matchHoldBeats * j.beat, j.beat);
        }

        private void RevealRow(ResultRow row)
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(this).SetUpdate(true);
            seq.Insert(0f, row.Enter());
            seq.Insert(0f, row.SettleBadge(j.rowSettleScale));
            seq.Insert(j.partIn * 0.5f, row.Count());
            Beat?.Invoke(MatchResultsBeat.Row);
            rowShown.Invoke();
        }

        // ---- Awards --------------------------------------------------------------------------------------------------

        private async Awaitable<float> PlayAwardsAsync(MatchResultsReport report, float next, CancellationToken token)
        {
            var j = m_Juice;
            float quarter = j.beat * 0.25f;
            await WaitUntilAsync(next, token);
            float clear = m_Overlay.ClearRows();
            m_Overlay.HideBanner();
            next = MatchIntroTiming.OnGrid(next + clear, j.beat);

            await WaitUntilAsync(next, token);
            float subtitle = m_Overlay.SetSubtitle(TextTables.Ui("MatchResults.Subtitle.Awards"));
            int count = Mathf.Min(report.Awards.Count, m_Overlay.CardCapacity);
            m_Overlay.LayOutCards(count);
            next = MatchIntroTiming.OnGrid(next + subtitle * 0.5f, j.beat);
            for (int i = 0; i < count; i++)
            {
                await WaitUntilAsync(next, token);
                var award = report.Awards[i];
                var card = m_Overlay.Card(i);
                var edge = award is ITeamMvpAward mvp ? mvp.TeamColor : award.Pilot.Color;
                card.Bind(award.Title, award.Pilot.Name.ToUpperForLocale(), award.Detail, award.Pilot.Color, edge, award.Pilot.Ship);
                card.Enter();
                Beat?.Invoke(MatchResultsBeat.Row);
                next += quarter * j.awardStaggerQuarters;
            }
            return MatchIntroTiming.OnGrid(next + j.partIn + j.awardsHoldBeats * j.beat, j.beat);
        }

        // ---- Standings -----------------------------------------------------------------------------------------------

        private async Awaitable<float> PlayStandingsAsync(MatchResultsReport report, float next, CancellationToken token)
        {
            var j = m_Juice;
            float quarter = j.beat * 0.25f;
            var standings = report.Standings;

            await WaitUntilAsync(next, token);
            float clear = m_Overlay.ClearRows();
            m_Overlay.HideBanner();
            next = MatchIntroTiming.OnGrid(next + clear, j.beat);

            await WaitUntilAsync(next, token);
            // The standings belong to the playlist, not the mode just played: its own icon and colour.
            float retitle = m_Overlay.Retitle(TextTables.Ui("MatchResults.Title.Standings"), StandingsSubtitle(standings),
                j.playlistIcon, Superficial35PaletteUtility.Get(j.playlistColor));
            var previous = standings.PreviousOrder;
            int count = Mathf.Min(previous.Count, m_Overlay.RowCapacity);
            string unit = ScoreText.PointsUnit;
            m_Overlay.LayOutRows(count, unit);

            int best = 1;
            foreach (var standing in standings.Rows)
                best = Mathf.Max(best, standing.Total);
            // Before the first match nobody has a place yet.
            bool firstMatch = standings.MatchesPlayed <= 1;

            m_RowByPrevious.Clear();
            var enter = DOTween.Sequence().SetId(this).SetUpdate(true);
            for (int i = 0; i < count; i++)
            {
                var standing = previous[i];
                var row = m_Overlay.Row(i);
                row.Bind(firstMatch ? string.Empty : ScoreText.Place(standing.PreviousPlacement),
                    standing.Pilot.Name.ToUpperForLocale(), null, standing.Pilot.Color, standing.Pilot.Ship, unit,
                    ScoreText.CountPoints(standing.PreviousTotal, standing.Total, j.countUpFrames),
                    standing.PreviousTotal / (float)best, standing.Total / (float)best, standing.Pilot.IsBot);
                row.SetHome(m_Overlay.SlotY(i));
                row.SetPips(standing.MatchPlacements);
                enter.Insert(i * j.partStagger, row.Enter());
                m_RowByPrevious.Add(row);
            }
            next = MatchIntroTiming.OnGrid(next + Mathf.Max(retitle, count * j.partStagger + j.partIn) + quarter, j.beat);

            // This match's points land one pilot at a time and the totals count up.
            for (int i = 0; i < count; i++)
            {
                await WaitUntilAsync(next, token);
                var row = m_RowByPrevious[i];
                int points = previous[i].LastPoints;
                if (points != 0)
                    row.ShowChip(ScoreText.Points(points));
                row.RevealLastPip();
                row.Count();
                Beat?.Invoke(MatchResultsBeat.Points);
                next += quarter * j.pointsStaggerQuarters;
            }
            next = MatchIntroTiming.OnGrid(next + j.countUp, j.beat);

            // Place changes: climbers overtake, droppers fall back, then the badges roll to their new places.
            await WaitUntilAsync(next, token);
            bool anyMoved = false;
            for (int i = 0; i < count; i++)
            {
                int now = IndexOf(standings.Rows, previous[i]);
                if (now < 0 || now >= count)
                    continue;
                int climbed = i - now;
                anyMoved |= climbed != 0;
                m_RowByPrevious[i].MoveTo(m_Overlay.SlotY(now), climbed);
            }
            if (anyMoved)
                Beat?.Invoke(MatchResultsBeat.PlaceChange);
            next = MatchIntroTiming.OnGrid(next + (anyMoved ? j.reorder : 0f), j.beat);

            // Top place first: each row that moved rolls its badge and shows the places it gained or lost.
            for (int now = 0; now < count; now++)
            {
                var standing = standings.Rows[now];
                int before = IndexOf(previous, standing);
                if (before < 0 || before >= count)
                    continue;
                bool placeChanged = firstMatch || standing.Placement != standing.PreviousPlacement;
                int climbed = before - now;
                bool showMove = j.showPlaceChange && climbed != 0 && !firstMatch;
                if (!placeChanged && !showMove)
                    continue;
                await WaitUntilAsync(next, token);
                var row = m_RowByPrevious[before];
                if (placeChanged)
                    row.RollPlace(ScoreText.Place(standing.Placement));
                if (showMove)
                    row.ShowPlaceChange(climbed, ScoreText.Count(Mathf.Abs(climbed)));
                next += quarter * j.placeRollQuarters;
            }
            next = MatchIntroTiming.OnGrid(next + j.partIn, j.beat);

            // After the last match the final order has already named the champion, so it holds a beat and hands over
            // to their showcase, the climax. After any other match the leader gets an accent.
            if (standings.IsComplete)
                return MatchIntroTiming.OnGrid(next + j.revealPauseBeats * j.beat, j.beat);

            bool tied = standings.Rows.Count > 1 && standings.Rows[1].Placement == 1;
            var leader = standings.Rows[0];

            // Callouts on their own beat: the leader's tag (match point, uncatchable) and the closest race.
            await WaitUntilAsync(next, token);
            var leaderState = PlaylistInsights.Leader(standings);
            int leaderRow = IndexOf(previous, leader);
            if (leaderState != LeaderState.Open && leaderRow >= 0 && leaderRow < count)
            {
                m_RowByPrevious[leaderRow].ShowTag(TextTables.Ui(leaderState == LeaderState.MatchPoint
                    ? "MatchResults.Tag.MatchPoint"
                    : "MatchResults.Tag.Uncatchable").ToUpperForLocale());
            }
            if (PlaylistInsights.TryGetRivalry(standings, j.rivalryWithin, out var chaser, out var ahead, out int gap))
                m_Overlay.ShowRivalry(TextTables.Ui("MatchResults.Rivalry", Colored(chaser.Pilot), gap, Colored(ahead.Pilot)));
            next = MatchIntroTiming.OnGrid(next + j.partIn + j.beat * 0.5f, j.beat);

            await WaitUntilAsync(next, token);
            string banner = tied
                ? TextTables.Ui("MatchResults.Banner.TiedLead")
                : TextTables.Ui("MatchResults.Banner.Leads", leader.Pilot.Name);
            float length = PlayBanner(banner, tied ? m_Overlay.Theme : leader.Pilot.Color, false);
            for (int now = 0; now < count && standings.Rows[now].Placement == 1; now++)
            {
                int before = IndexOf(previous, standings.Rows[now]);
                if (before >= 0 && before < count)
                    m_RowByPrevious[before].Highlight();
            }
            return MatchIntroTiming.OnGrid(next + length + j.standingsHoldBeats * j.beat, j.beat);
        }

        // ---- Champion ------------------------------------------------------------------------------------------------

        private async Awaitable<float> PlayChampionAsync(MatchResultsReport report, float next, CancellationToken token)
        {
            var standings = report.Standings;
            var j = m_Juice;
            m_Champions.Clear();
            foreach (var standing in standings.Rows)
            {
                if (standing.Placement == 1)
                    m_Champions.Add(standing);
            }

            await WaitUntilAsync(next, token);
            float clear = m_Overlay.ClearRows();
            m_Overlay.HideBanner();
            m_Overlay.Retitle(TextTables.Ui(m_Champions.Count > 1 ? "MatchResults.Title.Champions" : "MatchResults.Title.Champion"),
                TextTables.Ui("MatchResults.Subtitle.Champion"), j.playlistIcon, Superficial35PaletteUtility.Get(j.playlistColor));
            next = MatchIntroTiming.OnGrid(next + Mathf.Max(clear, j.partIn), j.beat);

            await WaitUntilAsync(next, token);
            float length = m_Overlay.PlayChampions(m_Champions, report.ChampionHighlights);
            Beat?.Invoke(MatchResultsBeat.Climax);
            climax.Invoke();
            if (j.arenaReacts)
                length = Mathf.Max(length, PowerOnArena());
            return MatchIntroTiming.OnGrid(next + length + j.championHoldBeats * j.beat, j.beat);
        }

        private static int IndexOf(IReadOnlyList<IPlaylistStanding> rows, IPlaylistStanding standing)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Pilot.Id == standing.Pilot.Id)
                    return i;
            }
            return -1;
        }

        // ---- Next match ----------------------------------------------------------------------------------------------

        // The last beat between matches: the table clears and the screen hands over to the next mode and map.
        private async Awaitable<float> PlayNextMatchAsync(MatchResultsReport report, float next, CancellationToken token)
        {
            var j = m_Juice;
            var preview = report.NextMatch;
            var standings = report.Standings;
            await WaitUntilAsync(next, token);
            float clear = m_Overlay.ClearRows();
            m_Overlay.HideBanner();
            m_Overlay.Retitle(TextTables.Ui("MatchResults.Title.UpNext"),
                TextTables.Ui("MatchResults.Subtitle.Match", standings.MatchesPlayed + 1, standings.MatchCount),
                preview.ModeIcon, preview.ThemeColor.a > 0f ? preview.ThemeColor : Superficial35Palette.Primary);
            next = MatchIntroTiming.OnGrid(next + Mathf.Max(clear, j.partIn), j.beat);

            await WaitUntilAsync(next, token);
            float length = m_Overlay.PlayNextMatch(preview, report.LaterMatches, standings.MatchesPlayed + 2);
            Beat?.Invoke(MatchResultsBeat.Row);

            // The rest of the playlist follows on its own beat, once the next match's names have landed.
            next = MatchIntroTiming.OnGrid(next + length, j.beat);
            await WaitUntilAsync(next, token);
            length = m_Overlay.PlayLaterMatches();
            return MatchIntroTiming.OnGrid(next + length + j.nextHoldBeats * j.beat, j.beat);
        }

        // A callsign in its pilot's colour, for rich-text lines.
        private static string Colored(ResultPilot pilot)
            => "<color=#" + ColorUtility.ToHtmlStringRGB(pilot.Color) + ">" + pilot.Name.ToUpperForLocale() + "</color>";

        // ---- Shared beats --------------------------------------------------------------------------------------------

        // The banner opens empty and the contenders' callsigns cycle through it, a quarter-beat each, slowing over the
        // last few and stopping on the winner (m_Contenders[0]). Returns the reveal beat.
        private async Awaitable<float> DrumrollAsync(float next, CancellationToken token)
        {
            var j = m_Juice;
            float quarter = j.beat * 0.25f;
            if (j.drumroll && m_Contenders.Count > 0)
            {
                await WaitUntilAsync(next, token);
                m_Overlay.OpenBanner();
                next += quarter * 2f;

                int ticks = j.drumrollTicks;
                int count = m_Contenders.Count;
                // Start where the cycle will end on the winner.
                int first = ((1 - ticks) % count + count) % count;
                for (int k = 0; k < ticks; k++)
                {
                    await WaitUntilAsync(next, token);
                    var (name, color) = m_Contenders[(first + k) % count];
                    m_Overlay.DrumrollTick(name, color, landed: k == ticks - 1);
                    Beat?.Invoke(MatchResultsBeat.DrumrollStep);
                    next += quarter * (k >= ticks - j.drumrollSlowTicks ? j.drumrollSlowQuarters : 1);
                }
            }
            return MatchIntroTiming.OnGrid(next + j.revealPauseBeats * j.beat, j.beat);
        }

        private float PlayBanner(string text, Color color, bool isClimax)
        {
            float length = m_Overlay.PlayBanner(text, color, isClimax);
            if (isClimax)
            {
                Beat?.Invoke(MatchResultsBeat.Climax);
                climax.Invoke();
                if (m_Juice.arenaReacts)
                    length = Mathf.Max(length, PowerOnArena());
            }
            else
            {
                Beat?.Invoke(MatchResultsBeat.Row);
            }
            return length;
        }

        // The sky flickers like lights coming up, then settles a little brighter than under the results.
        private float PowerOnArena()
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(this).SetUpdate(true);
            seq.Append(DOTween.To(() => m_ArenaDim, SetArenaDim, 0f, 0.04f));
            seq.Append(DOTween.To(() => m_ArenaDim, SetArenaDim, j.arenaDim, 0.05f));
            seq.Append(DOTween.To(() => m_ArenaDim, SetArenaDim, 0f, 0.04f));
            seq.Append(DOTween.To(() => m_ArenaDim, SetArenaDim, j.arenaDim * 0.5f, 0.05f));
            seq.Append(DOTween.To(() => m_ArenaDim, SetArenaDim, j.arenaDim * 0.6f, j.partIn).SetEase(Ease.OutCubic));
            return seq.Duration();
        }

        private void SetArenaDim(float extra)
        {
            m_ArenaDim = extra;
            foreach (var background in m_Backgrounds)
            {
                if (background != null)
                    background.SetPresentationDimming(extra);
            }
        }

        // ---- Text ----------------------------------------------------------------------------------------------------

        private static string MatchSubtitle(IPlaylistStandings standings) => standings != null
            ? TextTables.Ui("MatchResults.Subtitle.Match", standings.MatchesPlayed, standings.MatchCount)
            : TextTables.Ui("MatchResults.Subtitle.Final");

        private static string StandingsSubtitle(IPlaylistStandings standings) => standings.IsComplete
            ? TextTables.Ui("MatchResults.Subtitle.FinalStandings")
            : TextTables.Ui("MatchResults.Subtitle.Standings", standings.MatchesPlayed, standings.MatchCount);

        // A team's callsigns, each in its pilot's colour.
        private static string Members(IMatchResultEntry entry)
        {
            if (!entry.IsTeam)
                return null;

            string separator = TextTables.Ui("MatchResults.MemberSeparator");
            var builder = new StringBuilder();
            for (int i = 0; i < entry.Pilots.Count; i++)
            {
                var pilot = entry.Pilots[i];
                if (i > 0)
                    builder.Append(separator);
                builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(pilot.Color)).Append('>')
                    .Append(pilot.Name.ToUpperForLocale()).Append("</color>");
            }
            return builder.ToString();
        }

        // ---- Lifecycle -----------------------------------------------------------------------------------------------

        private void Setup(MatchResultsReport report, IReadOnlyList<GameObject> hudRoots)
        {
            m_Juice = juice;
            if (m_Juice == null)
            {
                m_Juice = ScriptableObject.CreateInstance<MatchResultsJuice>();
                m_OwnsJuice = true;
            }

            m_Backgrounds.Clear();
            m_Backgrounds.AddRange(FindObjectsByType<SpaceBackground>(FindObjectsInactive.Exclude));

            m_HudGroups.Clear();
            if (hudRoots != null)
            {
                foreach (var hud in hudRoots)
                {
                    if (hud == null)
                        continue;
                    if (!hud.TryGetComponent(out CanvasGroup group))
                        group = hud.AddComponent<CanvasGroup>();
                    group.DOFade(0f, m_Juice.hudFade).SetEase(Ease.InCubic).SetId(this).SetUpdate(true);
                    m_HudGroups.Add(group);
                }
            }

            var overlayObject = new GameObject("Match Results Overlay", typeof(RectTransform));
            overlayObject.transform.SetParent(transform, false);
            m_Overlay = overlayObject.AddComponent<MatchResultsOverlay>();
            m_Overlay.Build(m_Juice);
            m_Overlay.SetTheme(report.ThemeColor.a > 0f ? report.ThemeColor : Superficial35Palette.Primary);
            BindSkip();
        }

        private void Teardown()
        {
            UnbindSkip();
            // Complete rather than drop, so faded HUDs and the sky land on their resting values.
            DOTween.Kill(this, true);
            SetArenaDim(0f);
            m_Backgrounds.Clear();
            foreach (var group in m_HudGroups)
            {
                if (group != null)
                    group.alpha = 1f;
            }
            m_HudGroups.Clear();
            m_RowByPrevious.Clear();
            m_Contenders.Clear();
            m_Champions.Clear();
            if (m_Overlay != null)
                Destroy(m_Overlay.gameObject);
            if (m_OwnsJuice && m_Juice != null)
                Destroy(m_Juice);
            m_OwnsJuice = false;
            m_Overlay = null;
        }

        private float Elapsed => Time.unscaledTime - m_Clock;

        // Waits until the screen's clock reaches the given time, so every beat lands on the grid.
        private async Awaitable WaitUntilAsync(float clockTime, CancellationToken cancellationToken)
        {
            while (Elapsed < clockTime)
                await Awaitable.NextFrameAsync(cancellationToken);
        }

        private void OnDestroy()
        {
            // Destroyed mid-play (scene change, match abort): the shared skip action must not stay enabled.
            UnbindSkip();
            DOTween.Kill(this);
        }
    }
}
