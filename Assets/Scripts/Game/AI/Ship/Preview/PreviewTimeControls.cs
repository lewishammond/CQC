using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.AI.Ship.Preview
{
    /// <summary>
    /// Dev-only: slows, pauses and single-steps the game so you can watch what the AI does frame by frame.
    /// F2 pauses or resumes, F3 runs one physics tick while paused. Time goes back to normal when this is destroyed.
    /// </summary>
    public sealed class PreviewTimeControls : MonoBehaviour
    {
        private float m_Scale = 1f;
        private bool m_Paused;
        private bool m_StepRequested;

        /// <summary>The speed time runs at while not paused (1 = normal).</summary>
        public float Scale => m_Scale;

        public bool Paused => m_Paused;

        public void SetScale(float scale)
        {
            m_Scale = Mathf.Max(0f, scale);
            if (!m_Paused)
                Time.timeScale = m_Scale;
        }

        public void SetPaused(bool paused)
        {
            m_Paused = paused;
            Time.timeScale = paused ? 0f : m_Scale;
        }

        /// <summary>While paused, lets exactly one physics tick run.</summary>
        public void StepOnce()
        {
            if (!m_Paused)
                return;
            m_StepRequested = true;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.f2Key.wasPressedThisFrame)
                SetPaused(!m_Paused);
            if (keyboard.f3Key.wasPressedThisFrame)
                StepOnce();
        }

        private void FixedUpdate()
        {
            // Time ran for exactly this fixed update, so stop it again.
            if (m_StepRequested)
            {
                m_StepRequested = false;
                Time.timeScale = 0f;
            }
        }

        private void OnDestroy() => Time.timeScale = 1f;
    }
}
