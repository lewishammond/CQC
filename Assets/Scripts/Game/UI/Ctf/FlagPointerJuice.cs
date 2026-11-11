using UnityEngine;

namespace CQC.Game.UI.Ctf
{
    /// <summary>Tunables for <see cref="FlagPointer"/>, the always-on flag pointers around the player's ship.</summary>
    [CreateAssetMenu(menuName = "CQC/UI/Flag Pointer Juice", fileName = "FlagPointerJuice")]
    public sealed class FlagPointerJuice : ScriptableObject
    {
        [Header("Layout (view pixels)")]
        [Tooltip("Distance from the ship's centre to the arrow.")]
        public float ringRadius = 150f;
        [Tooltip("Distance from the arrow back towards the ship to the flag icon.")]
        public float iconOffset = 40f;
        [Tooltip("How far the arrow stays inside the view edges.")]
        public float edgeInset = 48f;
        [Tooltip("World units past the view edge before the target counts as off-screen.")]
        public float offscreenMargin = 1f;

        [Header("Size")]
        [Tooltip("Arrow height.")]
        public float arrowSize = 30f;
        [Tooltip("Flag icon height.")]
        public float iconSize = 32f;

        [Header("Look")]
        [Range(0f, 1f)] public float alpha = 0.95f;
        [Tooltip("Pulses per second on the own flag pointer while it is stolen or dropped.")]
        public float alertPulseRate = 2f;

        [Header("Motion")]
        public float fadeTime = 0.2f;
        [Tooltip("Scale a pointer settles from when its flag is taken, dropped or returned.")]
        public float pingScale = 1.35f;
        public float pingTime = 0.4f;
    }
}
