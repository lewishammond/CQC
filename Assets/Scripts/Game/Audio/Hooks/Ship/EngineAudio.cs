using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Engine sound for one <see cref="Engine"/>. Reads the engine's smoothed throttle each
    /// frame and feeds it to a loop, so loudness and pitch follow the flame. The engine itself
    /// knows nothing about sound. Put this on the engine's GameObject (or point it at one).
    /// </summary>
    public sealed class EngineAudio : MonoBehaviour
    {
        [SerializeField, Tooltip("Empty: the Engine on this GameObject.")]
        private Engine engine;

        [Tooltip("The constant engine sound. Its curves turn throttle into loudness and pitch.")]
        [SerializeField] private SoundCue loop;

        [Tooltip("Throttle at or below this makes no sound at all.")]
        [SerializeField, Range(0f, 0.5f)] private float silentBelow = 0.03f;

        [Tooltip("Optional burst when the engine kicks from idle to thrusting.")]
        [SerializeField] private SoundCue ignite;
        [Tooltip("Optional sigh when thrust is cut.")]
        [SerializeField] private SoundCue cutOff;
        [Tooltip("Throttle above this counts as thrusting.")]
        [SerializeField, Range(0.05f, 0.95f)] private float thrustingAbove = 0.35f;
        [Tooltip("Throttle has to drop this far below the line before it counts as cut, so it doesn't stutter.")]
        [SerializeField, Range(0f, 0.3f)] private float settleMargin = 0.1f;

        private SoundLoop m_Loop;
        private bool m_Thrusting;

        private void Awake()
        {
            if (engine == null)
                engine = GetComponent<Engine>();
        }

        private void OnDisable()
        {
            m_Loop.Stop();
            m_Loop = default;
            m_Thrusting = false;
        }

        private void Update()
        {
            if (engine == null)
                return;

            if (!engine.IsRunning)
            {
                if (m_Loop.IsPlaying)
                    m_Loop.Stop();
                m_Thrusting = false;
                return;
            }

            var throttle = engine.DisplayedThrottle;

            if (loop != null)
            {
                // Silent (and no voice used) while the engine idles.
                if (throttle > silentBelow)
                {
                    if (!m_Loop.IsPlaying)
                        m_Loop = Sound.Player.StartLoop(loop, engine.transform, this, 0f);
                    m_Loop.SetInput(throttle);
                }
                else if (m_Loop.IsPlaying)
                {
                    m_Loop.Stop(0.25f);
                    m_Loop = default;
                }
            }

            if (!m_Thrusting && throttle > thrustingAbove)
            {
                m_Thrusting = true;
                if (ignite != null)
                    Sound.Player.Play(ignite, engine.transform, this);
            }
            else if (m_Thrusting && throttle < thrustingAbove - settleMargin)
            {
                m_Thrusting = false;
                if (cutOff != null)
                    Sound.Player.Play(cutOff, engine.transform, this);
            }
        }
    }
}
