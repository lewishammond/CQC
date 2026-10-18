namespace CQC.Game.MatchResults
{
    /// <summary>A highlight from a match, e.g. "Most kills: ACE, 14 kills". Shown as a card after the match scores.</summary>
    public interface IMatchAward
    {
        /// <summary>What the award is for, already localised (e.g. "Most kills").</summary>
        string Title { get; }

        ResultPilot Pilot { get; }

        /// <summary>The stat behind it, already localised and formatted (e.g. "14 kills").</summary>
        string Detail { get; }
    }

    /// <summary>The standard <see cref="IMatchAward"/>.</summary>
    public sealed class MatchAward : IMatchAward
    {
        public MatchAward(string title, ResultPilot pilot, string detail)
        {
            Title = title ?? string.Empty;
            Pilot = pilot;
            Detail = detail ?? string.Empty;
        }

        public string Title { get; }
        public ResultPilot Pilot { get; }
        public string Detail { get; }
    }
}
