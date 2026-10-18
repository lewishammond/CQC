using CQC.Game.Localization;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.GameModes
{
    /// <summary>How an award's stat is passed to its detail text.</summary>
    public enum MatchAwardValueFormat
    {
        /// <summary>A whole number as {0}.</summary>
        Number,
        /// <summary>Seconds as minutes {0} and whole seconds {1}, e.g. "{0}:{1:00}".</summary>
        Duration,
        /// <summary>Seconds as minutes {0} and seconds with hundredths {1}, e.g. "{0}:{1:00.00}".</summary>
        PreciseTime,
        /// <summary>A 0–100 percentage as a whole number {0}.</summary>
        Percent,
    }

    /// <summary>Whether the highest or the lowest stat wins an award.</summary>
    public enum MatchAwardRanking
    {
        HighestWins,
        LowestWins,
    }

    /// <summary>
    /// One match award a game mode can hand out, e.g. "Most kills". The award goes to whichever pilot has the best value
    /// of <see cref="StatId"/>, which the match's stats provide. Modes list the awards they use on their description.
    /// </summary>
    [CreateAssetMenu(fileName = "New Match Award", menuName = "CQC/Game Mode/Match Award", order = 2002)]
    public sealed class MatchAwardDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("The stat this award ranks pilots by, e.g. \"kills\". Gameplay records stats under this id.")]
        private string statId;
        [SerializeField] private MatchAwardRanking ranking;
        [SerializeField, Tooltip("How the stat is passed to the detail text.")]
        private MatchAwardValueFormat valueFormat;
        [SerializeField, Tooltip("Only hand the award out when the best value reaches Threshold.")]
        private bool useThreshold;
        [SerializeField, Tooltip("With Use Threshold: the least (highest wins) or most (lowest wins) a winning value can be.")]
        private float threshold;
        [SerializeField, Tooltip("Award title, e.g. \"Most kills\". For a team MVP award {0} is the team name. Edit the text in the Content string table.")]
        private LocalizedString titleText = new();
        [SerializeField, Tooltip("The stat as shown, e.g. \"{0} kills\". See Value Format for the arguments. Edit the text in the Content string table.")]
        private LocalizedString detailText = new();

        public string StatId => statId;
        public MatchAwardRanking Ranking => ranking;
        public MatchAwardValueFormat ValueFormat => valueFormat;

        /// <param name="teamName">For a team MVP award, the team's name; otherwise ignored.</param>
        public string Title(string teamName = null) => teamName != null ? titleText.Resolve(teamName) : titleText.Resolve();

        /// <summary>The stat written out with <see cref="ValueFormat"/>'s arguments.</summary>
        public string Detail(float value)
        {
            switch (valueFormat)
            {
                case MatchAwardValueFormat.Duration:
                {
                    int seconds = Mathf.FloorToInt(Mathf.Max(0f, value));
                    return detailText.Resolve(seconds / 60, seconds % 60);
                }
                case MatchAwardValueFormat.PreciseTime:
                {
                    float time = Mathf.Max(0f, value);
                    int minutes = Mathf.FloorToInt(time / 60f);
                    return detailText.Resolve(minutes, time - minutes * 60f);
                }
                default:
                    return detailText.Resolve(Mathf.RoundToInt(value));
            }
        }

        /// <summary>True when <paramref name="a"/> beats <paramref name="b"/>.</summary>
        public bool IsBetter(float a, float b) => ranking == MatchAwardRanking.HighestWins ? a > b : a < b;

        /// <summary>False when the best value isn't good enough to hand the award out.</summary>
        public bool Qualifies(float value)
        {
            if (!useThreshold)
                return true;
            return ranking == MatchAwardRanking.HighestWins ? value >= threshold : value <= threshold;
        }
    }
}
