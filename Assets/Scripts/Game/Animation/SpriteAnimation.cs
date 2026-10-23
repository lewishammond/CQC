using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Animation
{
    /// <summary>A looping, low frame rate sprite animation (e.g. the banner that explains a game mode).</summary>
    [CreateAssetMenu(fileName = "New Sprite Animation", menuName = "CQC/Visuals/Sprite Animation", order = -920)]
    public class SpriteAnimation : ScriptableObject
    {
        [SerializeField] private Sprite[] frames = Array.Empty<Sprite>();
        [SerializeField, Min(1f), Tooltip("Playback speed. The generated game mode banners are authored for 20.")]
        private float framesPerSecond = 20f;

        public IReadOnlyList<Sprite> Frames => frames;
        public int FrameCount => frames.Length;
        public float FramesPerSecond => framesPerSecond;
        public float Duration => frames.Length / framesPerSecond;

        /// <summary>Frame index for the given time in seconds, looping. -1 when there are no frames.</summary>
        public int GetFrameIndex(float seconds)
        {
            if (frames.Length == 0)
                return -1;
            var index = (int)(Mathf.Max(0f, seconds) * framesPerSecond);
            return index % frames.Length;
        }

        public Sprite GetFrame(float seconds)
        {
            var index = GetFrameIndex(seconds);
            return index < 0 ? null : frames[index];
        }
    }
}
