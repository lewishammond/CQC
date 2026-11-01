namespace CQC.Game.Audio
{
    /// <summary>
    /// Handle to a playing loop. Safe to keep after the voice was stolen or stopped:
    /// calls on a stale handle do nothing.
    /// </summary>
    public readonly struct SoundLoop
    {
        private readonly SoundVoice m_Voice;
        private readonly int m_Generation;

        internal SoundLoop(SoundVoice voice, int generation)
        {
            m_Voice = voice;
            m_Generation = generation;
        }

        public bool IsPlaying => m_Voice != null && m_Voice.Generation == m_Generation && m_Voice.IsBusy;

        /// <summary>Feed the loop's input each frame (e.g. engine throttle 0-1).</summary>
        public void SetInput(float input01)
        {
            if (IsPlaying)
                m_Voice.SetLoopInput(input01);
        }

        public void Stop(float fadeSeconds = 0.15f)
        {
            if (IsPlaying)
                m_Voice.FadeOut(fadeSeconds);
        }
    }
}
