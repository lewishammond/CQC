using TMPro;
using UnityEngine;

namespace CQC.Game.UI.Ctf
{
    /// <summary>Every tunable of the Capture the Flag team score readout. Edit the asset in Assets/Data/CTF.</summary>
    [CreateAssetMenu(menuName = "CQC/CTF/CTF Score Hud Juice", fileName = "CtfScoreHudJuice")]
    public sealed class CtfScoreHudJuice : ScriptableObject
    {
        [Header("Look")]
        public Sprite plateSprite;
        public TMP_FontAsset scoreFont;
        public float scoreSize = 44f;
        [Tooltip("Size of one team's plate, in reference pixels.")]
        public Vector2 plateSize = new(96f, 64f);
        [Tooltip("Gap between the two teams' plates, in reference pixels.")]
        public float plateGap = 12f;
        [Tooltip("Height of the team-colour strip along the bottom of each plate, in reference pixels.")]
        public float accentHeight = 6f;

        [Header("Place (top centre of the whole screen)")]
        [Tooltip("Distance from the top of the screen to the top of the plates, in reference pixels.")]
        public float topOffset = 24f;

        [Header("Motion")]
        public float enterTime = 0.28f;
        [Tooltip("How far it slides up as it enters, in reference pixels.")]
        public float enterSlide = 18f;
        [Tooltip("Stagger between the two plates entering.")]
        public float stagger = 0.04f;
        [Tooltip("Normal tier: a team's score settles from this scale when it goes up.")]
        public float scoreSettleFrom = 1.15f;
        public float scoreSettleTime = 0.28f;
    }
}
