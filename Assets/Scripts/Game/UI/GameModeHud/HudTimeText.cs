using CQC.Game.Localization;
using UnityEngine;

namespace CQC.Game.UI.GameModeHud
{
    public enum HudTimeFormat
    {
        /// <summary>m:ss</summary>
        MinutesSeconds,
        /// <summary>m:ss.ss</summary>
        MinutesSecondsHundredths,
    }

    public static class HudTimeText
    {
        /// <summary>The value <see cref="Format"/> shows, so callers re-format only when it changes.</summary>
        public static int Quantize(float seconds, HudTimeFormat format) => format switch
        {
            HudTimeFormat.MinutesSecondsHundredths => Mathf.FloorToInt(Mathf.Max(0f, seconds) * 100f),
            _ => Mathf.CeilToInt(Mathf.Max(0f, seconds)),
        };

        public static string Format(float seconds, HudTimeFormat format)
        {
            int quantized = Quantize(seconds, format);
            if (format == HudTimeFormat.MinutesSecondsHundredths)
            {
                float time = quantized / 100f;
                int minutes = Mathf.FloorToInt(time / 60f);
                return TextTables.Ui("MatchResults.Value.RaceTime", minutes, time - minutes * 60f);
            }

            return TextTables.Ui("MatchResults.Value.Clock", quantized / 60, quantized % 60);
        }
    }
}
