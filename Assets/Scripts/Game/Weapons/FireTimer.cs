using System;

namespace CQC.Game.Weapons
{
    public class FireTimer : ITimer
    {
        public float Remaining { get; private set; } = 0f;

        private bool m_IsPaused = true;
        
        public event EventHandler Done;
        public void Start(float time)
        {
            m_IsPaused = false;
            Remaining = time;
        }

        public void Stop()
        {
            m_IsPaused = true;
        }

        public void Advance(float deltaTime)
        {
            if (m_IsPaused)
                return;
            
            if(Remaining <= 0f)
                return;

            Remaining -= deltaTime;

            if (Remaining <= 0f)
            {
                Done?.Invoke(this, null);
                m_IsPaused = true;
            }
        }

        public bool IsDone()
        {
            return Remaining <= 0f;
        }
    }

    public interface ITimer
    {
        event EventHandler Done;
        public void Start(float time);
        public void Stop();
        public void Advance(float deltaTime);
        public bool IsDone();
    }
}
