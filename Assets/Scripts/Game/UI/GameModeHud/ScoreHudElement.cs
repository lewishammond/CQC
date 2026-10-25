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

        /// <summary>True when <paramref name="scorer"/> is this HUD's player. Always false on the match-wide HUD.</summary>
        protected bool IsViewer(IScoreable scorer) => Context.Viewer != null && Equals(Context.Viewer, scorer);

        protected float GetScore(IScoreable scorer) => Context.Scoreboard.GetValue(scorer);

        protected string FormatScore(float value) => ScoreText.Format(Context.Description.ScoreFormat, value, false);
    }
}
