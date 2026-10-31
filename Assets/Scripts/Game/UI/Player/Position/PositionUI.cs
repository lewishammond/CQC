using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.MatchResults;
using Game.Player;
using TMPro;
using UnityEngine;

namespace CQC.Game.UI.Player
{
    /// <summary>
    /// The viewing player's current placement, e.g. "1st". Goes in a mode's per-player HUD prefab; hides itself on
    /// the match-wide HUD, where there is no single player to place.
    /// </summary>
    public class PositionUI : ScoreHudElement
    {
        private const int MaxPlacement = 8;

        [SerializeField, Tooltip("Shows the placement on one line: the number in bold, then the ordinal (e.g. \"th\").")]
        private TMP_Text placementText;

        private readonly Dictionary<IScoreable, float> m_Scores = new();
        private readonly string[] m_Placements = new string[MaxPlacement];
        private int m_ShownPlacement;

        protected override void OnScoresReset(GameModeHudContext context)
        {
            gameObject.SetActive(context.IsPerPlayer);
            if (!context.IsPerPlayer)
                return;

            BuildPlacementText();
            m_ShownPlacement = 0;
            Refresh();
        }

        protected override void OnScoreChanged(IScoreable scorer, float total) => Refresh();

        private void Refresh()
        {
            if (!IsObserving || !Context.IsPerPlayer)
                return;

            int placement = Mathf.Clamp(GetViewerPlacement(), 1, MaxPlacement);
            if (placement == m_ShownPlacement)
                return;

            m_ShownPlacement = placement;
            if (placementText != null)
                placementText.text = m_Placements[placement - 1];
        }

        // Ties share a placement: one plus everyone strictly ahead. Players yet to score count as 0.
        private int GetViewerPlacement()
        {
            m_Scores.Clear();
            Context.Scoreboard.ReadScores(m_Scores);
            // Team modes rank the teams; everyone else ranks pilots.
            if (Context.Events != null && Context.Events.Teams.Count > 0)
            {
                foreach (var team in Context.Events.Teams)
                    m_Scores.TryAdd(team, 0f);
            }
            else
            {
                foreach (var player in Context.Players)
                    m_Scores.TryAdd(player, 0f);
            }

            bool lowerIsBetter = Context.Description.ScoreFormat == MatchScoreFormat.FinishTime;
            float viewerScore = m_Scores.GetValueOrDefault(ViewerScorer);
            int ahead = 0;
            foreach (var score in m_Scores.Values)
            {
                if (lowerIsBetter ? score < viewerScore : score > viewerScore)
                    ahead++;
            }

            return ahead + 1;
        }

        // Splits each localised place ("1st", "1er", "1.") into its leading number and the rest, once per match.
        private void BuildPlacementText()
        {
            for (int i = 0; i < MaxPlacement; i++)
            {
                string place = ScoreText.Place(i + 1);
                int digits = 0;
                while (digits < place.Length && char.IsDigit(place[digits]))
                    digits++;

                m_Placements[i] = digits > 0
                    ? $"<b>{place.Substring(0, digits)}</b>{place.Substring(digits)}"
                    : $"<b>{place}</b>";
            }
        }
    }
}
