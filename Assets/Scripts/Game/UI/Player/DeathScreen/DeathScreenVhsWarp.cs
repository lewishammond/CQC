using CQC.Game.PostFx;
using CQC.Game.UI.GameModeHud;
using DG.Tweening;
using UnityEngine;

namespace CQC.Game.UI.Player
{
    /// <summary>
    /// Fades a lens warp and VHS scan look over this player's camera while their death screen is up, and quickly back
    /// out when they respawn. Sits beside <see cref="PlayerDeathScreen"/> on DeathScreenPlayerHud.prefab. The camera is
    /// the one the player's HUD canvas renders through, so other players' views are untouched.
    /// </summary>
    public class DeathScreenVhsWarp : PlayerDeathScreenBase
    {
        [SerializeField, Min(0f)] private float fadeInSeconds = 0.5f;
        [SerializeField] private Ease fadeInEase = Ease.OutSine;
        [SerializeField, Min(0f), Tooltip("Kept short: the player is back in control.")]
        private float fadeOutSeconds = 0.2f;
        [SerializeField] private Ease fadeOutEase = Ease.OutCubic;
        [SerializeField] private VhsWarpSettings look = VhsWarpSettings.Default;

        private VhsWarpEffect m_Effect;
        private Tween m_Fade;

        protected override void OnShowDeathScreen(in DeathScreenInfo info)
        {
            m_Effect ??= FindEffect();
            Fade(1f, fadeInSeconds, fadeInEase);
        }

        protected override void OnCountdownSecond(int secondsLeft)
        {
        }

        protected override void OnHideDeathScreen()
        {
            Fade(0f, fadeOutSeconds, fadeOutEase);
        }

        private void Fade(float weight, float seconds, Ease ease)
        {
            if (m_Effect == null)
                return;
            m_Effect.Settings = look;
            m_Fade?.Kill();
            m_Fade = DOTween.To(() => m_Effect.Weight, w => m_Effect.Weight = w, weight, seconds)
                .SetEase(ease)
                .SetLink(gameObject);
        }

        private void OnDisable()
        {
            m_Fade?.Kill();
            if (m_Effect != null)
                m_Effect.Weight = 0f;
        }

        private VhsWarpEffect FindEffect()
        {
            var canvas = GetComponentInParent<Canvas>(true);
            var camera = canvas != null ? canvas.rootCanvas.worldCamera : null;
            if (camera == null)
                return null;
            return camera.TryGetComponent(out VhsWarpEffect effect) ? effect : camera.gameObject.AddComponent<VhsWarpEffect>();
        }
    }
}
