using System;
using System.Collections.Generic;
using System.Threading;
using CQC.Game.MatchResults;
using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.MatchResults;
using UnityEngine;
using UnityEngine.Events;

namespace CQC.Game.MatchEnd
{
    /// <summary>
    /// Runs the end of a match: records stats from GO, then when the match ends plays the results screen (scores,
    /// awards, and in a playlist the standings, champion and up next), hiding the players' HUDs while it shows.
    /// Belongs on the match-wide HUD, next to a <see cref="MatchResultsScreen"/>.
    /// </summary>
    public sealed class MatchResultsHudElement : GameModeHudElement
    {
        [SerializeField] private MatchResultsScreen screen;
        [SerializeField, Tooltip("Most award cards to hand out.")]
        [Min(0)] private int maxAwards = 4;
        [SerializeField, Tooltip("Runs once the results screen has closed: the next match or back to the menu.")]
        private UnityEvent closed = new();

        private readonly MatchStatsRecorder m_Stats = new();
        private readonly ResultShipPreviews m_Ships = new();

        public UnityEvent Closed => closed;

        protected override void OnObserve(GameModeHudContext context)
        {
            context.Runner.MatchStarted += OnMatchStarted;
            context.Runner.MatchEnded += OnMatchEnded;
            if (context.Players != null)
                m_Ships.Load(context.Players);
            if (context.Events != null)
                m_Ships.Load(context.Events.Scoreables);
            if (context.Runner.IsRunning)
                OnMatchStarted();
        }

        protected override void OnStopObserving(GameModeHudContext context)
        {
            context.Runner.MatchStarted -= OnMatchStarted;
            context.Runner.MatchEnded -= OnMatchEnded;
            m_Stats.Stop();
            m_Ships.Dispose();
        }

        private void OnMatchStarted() => m_Stats.Start(Context.Events);

        private void OnMatchEnded()
        {
            m_Stats.Stop();
            if (screen == null || screen.IsPlaying)
                return;
            if (!MatchRunnerResults.TryCreateReport(Context.Runner, out var report, m_Ships.Get))
            {
                Debug.LogWarning($"{name}: the match ended with no scores to show.", this);
                closed.Invoke();
                return;
            }

            var description = Context.Description;
            report.Awards = MatchAwardPicker.Pick(report.Result, description.Awards, description.TeamMvpAward, m_Stats,
                maxAwards);
            PlaylistResults.AddTo(report);
            _ = PlayAsync(report, Context.Runner.HudRoots, destroyCancellationToken);
        }

        private async Awaitable PlayAsync(MatchResultsReport report, IReadOnlyList<GameObject> hudRoots,
            CancellationToken cancellationToken)
        {
            try
            {
                await screen.PlayAsync(report, hudRoots, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            closed.Invoke();
        }
    }
}
