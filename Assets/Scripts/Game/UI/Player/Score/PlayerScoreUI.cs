using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.MatchResults;
using DG.Tweening;
using Game.Player;
using TMPro;
using UnityEngine;

namespace CQC.Game.UI.Player
{
    /// <summary>
    /// The viewing player's own score with the mode's unit, e.g. "12 KILLS". Goes in a mode's per-player HUD prefab;
    /// hides itself on the match-wide HUD.
    /// </summary>
    public class PlayerScoreUI : ScoreHudElement
    {
        [SerializeField, Tooltip("Shows the score and the mode's unit on one line, e.g. \"<b>10</b> KILLS\".")]
        private TMP_Text valueText;

        [Header("Settle on change")]
        [SerializeField, Range(1f, 1.15f)] private float settleScale = 1.15f;
        [SerializeField, Min(0f)] private float settleSeconds = 0.25f;

        private string m_Unit;

        protected override void OnScoresReset(GameModeHudContext context)
        {
            gameObject.SetActive(context.IsPerPlayer);
            if (!context.IsPerPlayer)
                return;

            string colour = ColorUtility.ToHtmlStringRGBA(context.Viewer.PlayerColor);
            m_Unit = $"<color=#{colour}>{ScoreText.Unit(context.Description.ScoreFormat)}</color>";
            ShowScore(GetScore(context.Viewer));
        }

        protected override void OnScoreChanged(IScoreable scorer, float total)
        {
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
            if (valueText != null)
                valueText.text = $"<b>{FormatScore(total)}</b> {m_Unit}";
        }

        protected override void OnDestroy()
        {
            if (valueText != null)
                valueText.rectTransform.DOKill();
            base.OnDestroy();
        }
    }
}
