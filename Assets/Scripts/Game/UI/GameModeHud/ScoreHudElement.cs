using CQC.Game.UI.MatchResults;
using Game.Player;

namespace CQC.Game.UI.GameModeHud
{
    /// <summary>
    /// Base for score displays. Observes the mode's scoreboard whatever its value type, and formats by the mode's
    /// <see cref="CQC.Game.GameModes.MatchScoreFormat"/>.
    /// </summary>
    public abstract class ScoreHudElement : GameModeHudElement
    {
        protected sealed override void OnObserve(GameModeHudContext context)
        {
            context.Scoreboard.ValueChanged += OnScoreChanged;
            OnScoresReset(context);
        }

        protected sealed override void OnStopObserving(GameModeHudContext context)
            => context.Scoreboard.ValueChanged -= OnScoreChanged;

        /// <summary>Show the current scores from scratch, e.g. by reading each of the context's players.</summary>
        protected abstract void OnScoresReset(GameModeHudContext context);

        /// <summary>One entry's total changed. Use <see cref="IsViewer"/> to filter in a per-player HUD.</summary>
        protected abstract void OnScoreChanged(IScoreable scorer, float total);

        /// <summary>True when <paramref name="scorer"/> is who this HUD's player scores for: their team in team modes,
        /// otherwise the player. Always false on the match-wide HUD.</summary>
        protected bool IsViewer(IScoreable scorer) => ViewerScorer != null && Equals(ViewerScorer, scorer);

        /// <summary>Who this HUD's player scores for: their team in team modes, otherwise the player; null on the
        /// match-wide HUD.</summary>
        protected IScoreable ViewerScorer
        {
            get
            {
                if (Context.Viewer == null)
                    return null;
                if (Context.Events != null && Context.Events.TryGetTeam(Context.Viewer.PlayerID, out var team))
                    return team;
                return Context.Viewer;
            }
        }

        /// <summary>The team the viewer is up against in a team mode; null otherwise.</summary>
        protected ITeam OpposingTeam
        {
            get
            {
                if (Context.Events == null || ViewerScorer is not ITeam own)
                    return null;
                foreach (var team in Context.Events.Teams)
                {
                    if (team != own)
                        return team;
                }
                return null;
            }
        }

        protected float GetScore(IScoreable scorer) => Context.Scoreboard.GetValue(scorer);

        protected string FormatScore(float value) => ScoreText.Format(Context.Description.ScoreFormat, value, false);
    }
}
