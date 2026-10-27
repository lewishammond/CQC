using CQC.Game.Localization;
using CQC.Game.UI.GameModeHud;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Player
{
    /// <summary>
    /// The death screen in each player's split-screen HUD. Lives on DeathScreenPlayerHud.prefab, which the mode spawns
    /// per player. <see cref="PlayerDeathScreenBase"/> works out when to call these; build the visuals here.
    /// PlayerColour is this player's colour; Viewer is the player. Try it in Assets/Scenes/Devs/DeathScreenDebug.unity.
    /// </summary>
    public class PlayerDeathScreen : PlayerDeathScreenBase
    {
        [SerializeField] private TMP_Text offlineText;
        [SerializeField] private TMP_Text respawnInText;
        [SerializeField, Tooltip("The whole panel: background and texts fade together.")]
        private CanvasGroup panel;
        [SerializeField, Tooltip("Full-view tint, coloured with this player's colour.")]
        private Image backgroundImage;
        [SerializeField, Range(0f, 1f), Tooltip("Tint strength. Kept low so the white text reads clearly over it.")]
        private float tintAlpha = 0.35f;

        [Header("Fade")]
        [SerializeField, Min(0f)] private float fadeInSeconds = 0.35f;
        [SerializeField] private Ease fadeInEase = Ease.OutQuad;
        [SerializeField, Min(0f), Tooltip("Kept short: the player is back in control.")]
        private float fadeOutSeconds = 0.18f;
        [SerializeField] private Ease fadeOutEase = Ease.OutCubic;

        private void Awake()
        {
            panel.alpha = 0f;
        }

        protected override void OnShowDeathScreen(in DeathScreenInfo info)
        {
            Color tint = PlayerColour;
            tint.a = tintAlpha;
            backgroundImage.color = tint;
            offlineText.text = TextTables.Ui("DeathScreen.PilotOffline").ToUpperForLocale();
            respawnInText.gameObject.SetActive(info.WillRespawn);
            Fade(1f, fadeInSeconds, fadeInEase);
        }

        protected override void OnCountdownSecond(int secondsLeft)
        {
            respawnInText.text = TextTables.Ui("DeathScreen.RespawnIn", secondsLeft).ToUpperForLocale();
        }

        protected override void OnHideDeathScreen()
        {
            Fade(0f, fadeOutSeconds, fadeOutEase);
        }

        private void Fade(float alpha, float seconds, Ease ease)
        {
            panel.DOKill();
            panel.DOFade(alpha, seconds).SetEase(ease).SetLink(gameObject);
        }
    }
}
