using CQC.Game.Localization;
using CQC.Game.UI.GameModeHud;
using DG.Tweening;
using Game.Player;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Player
{
    /// <summary>
    /// The death screen in each player's split-screen HUD. Lives on DeathScreenPlayerHud.prefab, which every mode spawns
    /// per player. <see cref="PlayerDeathScreenBase"/> works out when to call these; build the visuals here.
    /// PlayerColour is this player's colour; Viewer is the player. Try it in Assets/Scenes/Devs/DeathScreenDebug.unity.
    /// </summary>
    public class PlayerDeathScreen : PlayerDeathScreenBase
    {
        [SerializeField] private TMP_Text offlineText;
        [SerializeField] private TMP_Text respawnInText;
        [SerializeField, Tooltip("Smaller line under the respawn timer naming who made the kill. Hidden for suicides.")]
        private TMP_Text killedByText;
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
            killedByText.gameObject.SetActive(info.Killer != null);
            if (info.Killer != null)
                killedByText.text = KilledByLine(info.Killer);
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

        /// <summary>A random "killed by" phrase from the UI table, with the killer's name in their colour.</summary>
        private static string KilledByLine(IScoreable killer)
        {
            string key = KilledByKeys[Random.Range(0, KilledByKeys.Length)];
            string name = $"<color=#{ColorUtility.ToHtmlStringRGB(killer.DisplayColor)}>{killer.DisplayName.ToUpperForLocale()}</color>";
            // Upper-case the phrase before inserting the name so the colour tag survives untouched.
            return TextTables.Ui(key, "\u0001").ToUpperForLocale().Replace("\u0001", name);
        }

        /// <summary>UI table keys for the "killed by" line; {0} is the killer's name. Add a key here and in the table for more.</summary>
        [NoAutoStaticsCleanup] private static readonly string[] KilledByKeys =
        {
            "DeathScreen.KilledBy.OwnedBy",
            "DeathScreen.KilledBy.SmokedBy",
            "DeathScreen.KilledBy.GotYou",
            "DeathScreen.KilledBy.WreckedBy",
            "DeathScreen.KilledBy.DeletedBy",
            "DeathScreen.KilledBy.SentHome",
        };

        private void Fade(float alpha, float seconds, Ease ease)
        {
            panel.DOKill();
            panel.DOFade(alpha, seconds).SetEase(ease).SetLink(gameObject);
        }
    }
}
