using UnityEngine;

namespace CQC.Game.Audio
{
    /// <summary>
    /// The only thing audio hooks talk to. Gameplay code never sees this.
    /// Pass the calling hook as <c>source</c> so the Sound Monitor can show who played what.
    /// </summary>
    public interface ISoundPlayer
    {
        /// <summary>Fire-and-forget at a world position.</summary>
        void Play(SoundCue cue, Vector2 position, Object source, float loudnessScale = 1f, float pitchScale = 1f);

        /// <summary>Fire-and-forget that rides along with a moving object.</summary>
        void Play(SoundCue cue, Transform follow, Object source, float loudnessScale = 1f, float pitchScale = 1f);

        /// <summary>Fire-and-forget that returns a handle, so it can be faded out early with <see cref="SoundLoop.Stop"/>.</summary>
        SoundLoop PlayTracked(SoundCue cue, Vector2 position, Object source, float loudnessScale = 1f, float pitchScale = 1f);

        /// <summary>Start a looping sound driven by a 0-1 input (throttle, charge...).</summary>
        SoundLoop StartLoop(SoundCue cue, Transform follow, Object source, float input01 = 0f);
    }
}
