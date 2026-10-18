using CQC.Game.GameModes;
using CQC.Game.Localization;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.UI.MatchResults
{
    /// <summary>
    /// A number counting up to its final text. Every step is formatted up front, so sampling it each frame allocates
    /// nothing.
    /// </summary>
    internal sealed class CountRoll
    {
        private readonly string[] m_Frames;

        public CountRoll(string[] frames) => m_Frames = frames;

        public string Final => m_Frames[m_Frames.Length - 1];

        /// <summary>The text at <paramref name="progress"/> (0 = start value, 1 = final).</summary>
        public string Evaluate(float progress)
        {
            if (progress >= 1f)
                return Final;
            return m_Frames[Mathf.Clamp((int)(progress * (m_Frames.Length - 1)), 0, m_Frames.Length - 1)];
        }
    }

    /// <summary>How scores read on the results screen, per <see cref="MatchScoreFormat"/>. All text from the UI table.</summary>
    [NoAutoStaticsCleanup] // Immutable lookup data only.
    public static class ScoreText
    {
        private static readonly string[] s_PlaceKeys =
        {
            "MatchResults.Place.1", "MatchResults.Place.2", "MatchResults.Place.3", "MatchResults.Place.4",
            "MatchResults.Place.5", "MatchResults.Place.6", "MatchResults.Place.7", "MatchResults.Place.8",
        };

        public static string Place(int placement)
            => TextTables.Ui(s_PlaceKeys[Mathf.Clamp(placement, 1, s_PlaceKeys.Length) - 1]).ToUpperForLocale();

        public static string Unit(MatchScoreFormat format) => TextTables.Ui(format switch
        {
            MatchScoreFormat.Kills => "MatchResults.Unit.Kills",
            MatchScoreFormat.Captures => "MatchResults.Unit.Captures",
            MatchScoreFormat.ZoneTime => "MatchResults.Unit.ZoneTime",
            MatchScoreFormat.Loot => "MatchResults.Unit.Loot",
            MatchScoreFormat.FinishTime => "MatchResults.Unit.FinishTime",
            MatchScoreFormat.Distance => "MatchResults.Unit.Distance",
            _ => "MatchResults.Unit.Lives",
        }).ToUpperForLocale();

        public static string PointsUnit => TextTables.Ui("MatchResults.Unit.Points").ToUpperForLocale();

        public static string Format(MatchScoreFormat format, float value, bool isOut)
        {
            switch (format)
            {
                case MatchScoreFormat.ZoneTime:
                {
                    int seconds = Mathf.FloorToInt(Mathf.Max(0f, value));
                    return TextTables.Ui("MatchResults.Value.Clock", seconds / 60, seconds % 60);
                }
                case MatchScoreFormat.Loot:
                    return TextTables.Ui("MatchResults.Value.Loot", Mathf.RoundToInt(value));
                case MatchScoreFormat.FinishTime:
                {
                    if (isOut)
                        return TextTables.Ui("MatchResults.Value.DidNotFinish");
                    float time = Mathf.Max(0f, value);
                    int minutes = Mathf.FloorToInt(time / 60f);
                    return TextTables.Ui("MatchResults.Value.RaceTime", minutes, time - minutes * 60f);
                }
                case MatchScoreFormat.Distance:
                    return TextTables.Ui("MatchResults.Value.Distance", Mathf.RoundToInt(value));
                case MatchScoreFormat.Lives when isOut:
                    return TextTables.Ui("MatchResults.Value.Out");
                default:
                    return Count(Mathf.RoundToInt(value));
            }
        }

        public static string Count(int value) => TextTables.Ui("MatchResults.Value.Count", value);

        public static string Points(int points) => TextTables.Ui("MatchResults.Points", points);

        /// <summary>
        /// A score counting up from zero. Pilots who are out count up to what they had (lives fall to OUT, a race
        /// with no finish shows DNF straight away).
        /// </summary>
        internal static CountRoll CountUp(MatchScoreFormat format, float value, bool isOut, int steps)
        {
            if (isOut && format is MatchScoreFormat.FinishTime or MatchScoreFormat.Lives)
                return new CountRoll(new[] { Format(format, value, true) });

            var frames = new string[Mathf.Max(2, steps)];
            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = Format(format, value * i / (frames.Length - 1), false);
            }
            return new CountRoll(frames);
        }

        /// <summary>A playlist total counting from <paramref name="from"/> to <paramref name="to"/>.</summary>
        internal static CountRoll CountPoints(int from, int to, int steps)
        {
            int count = Mathf.Clamp(Mathf.Abs(to - from) + 1, 1, Mathf.Max(2, steps));
            var frames = new string[count];
            for (int i = 0; i < count; i++)
            {
                int v = count == 1 ? to : Mathf.RoundToInt(Mathf.Lerp(from, to, i / (float)(count - 1)));
                frames[i] = Count(v);
            }
            return new CountRoll(frames);
        }
    }
}
