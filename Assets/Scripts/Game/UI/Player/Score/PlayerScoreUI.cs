using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.MatchResults;
using DG.Tweening;
using Game.Player;
using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine;

namespace CQC.Game.UI.Player
{
    /// <summary>
    /// The viewing player's own score with the mode's unit, e.g. "12 KILLS". In team modes it is the team's score, then
    /// the other team's in their colour, e.g. "12 KILLS  9". With a hold limit (King of the Hill) the target follows the
    /// score in the muted colour, e.g. "0:42 / 1:00 HELD", so players can see how much hold time is left. Goes in a mode's per-player HUD prefab; hides itself on the
    /// match-wide HUD.
    /// </summary>
    public class PlayerScoreUI : ScoreHudElement
    {
        [SerializeField, Tooltip("Shows the score and the mode's unit on one line, e.g. \"<b>10</b> KILLS\".")]
        private TMP_Text valueText;

        [Header("Settle on change")]
        [SerializeField, Range(1f, 1.15f)] private float settleScale = 1.15f;
        [SerializeField, Min(0f)] private float settleSeconds = 0.25f;

        private string m_Unit;
        private string m_OpponentColour;
        private string m_Limit;

        protected override void OnScoresReset(GameModeHudContext context)
        {
            gameObject.SetActive(context.IsPerPlayer);
            if (!context.IsPerPlayer)
                return;

            var scorer = ViewerScorer;
            string colour = ColorUtility.ToHtmlStringRGBA(scorer.DisplayColor);
            m_Unit = $"<color=#{colour}>{ScoreText.Unit(context.Description.ScoreFormat)}</color>";
            var opponent = OpposingTeam;
            m_OpponentColour = opponent != null ? ColorUtility.ToHtmlStringRGBA(opponent.DisplayColor) : null;
            m_Limit = context.TryGetRule(out HoldLimitRule hold) && !hold.IsUnlimited
                ? $"<color=#{ColorUtility.ToHtmlStringRGB(Superficial35Palette.TextMuted)}> / {FormatScore(hold.HoldSeconds)}</color>"
                : string.Empty;
            ShowScore(GetScore(scorer));
        }

        protected override void OnScoreChanged(IScoreable scorer, float total)
        {
            bool opponent = m_OpponentColour != null && Equals(scorer, OpposingTeam);
            if (opponent)
            {
                ShowScore(GetScore(ViewerScorer));
                return;
            }
            if (!IsViewer(scorer))
                return;

            ShowScore(total);
            if (valueText == null)
                return;

            var target = valueText.rectTransform;
            target.DOKill(true);
            target.localScale = Vector3.one * settleScale;
            target.DOScale(1f, settleSeconds).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
        }

        private void ShowScore(float total)
        {
            if (valueText == null)
                return;
            valueText.text = m_OpponentColour == null
                ? $"<b>{FormatScore(total)}</b>{m_Limit} {m_Unit}"
                : $"<b>{FormatScore(total)}</b>{m_Limit} {m_Unit}  <color=#{m_OpponentColour}>{FormatScore(GetScore(OpposingTeam))}</color>";
        }

        protected override void OnDestroy()
        {
            if (valueText != null)
                valueText.rectTransform.DOKill();
            base.OnDestroy();
        }
    }
}
