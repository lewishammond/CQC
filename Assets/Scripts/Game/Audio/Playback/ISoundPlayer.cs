using UnityEngine;

namespace CQC.Game.Audio
{
    /// <summary>
    /// The only thing audio hooks talk to. Gameplay code never sees this.
    /// </summary>
    public interface ISoundPlayer
    {
        /// <summary>Fire-and-forget at a world position.</summary>
        void Play(SoundCue cue, Vector2 position, float loudnessScale = 1f, float pitchScale = 1f);

        /// <summary>Fire-and-forget that rides along with a moving object.</summary>
        void Play(SoundCue cue, Transform follow, float loudnessScale = 1f, float pitchScale = 1f);

        /// <summary>Start a looping sound driven by a 0-1 input (throttle, charge...).</summary>
        SoundLoop StartLoop(SoundCue cue, Transform follow, float input01 = 0f);
    }
}
