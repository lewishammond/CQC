using CQC.Game.Props.CTF;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>Sounds for a Capture the Flag flag. Put it on the Flag prefab (next to the FlagState).</summary>
    public sealed class FlagAudio : MonoBehaviour
    {
        [Tooltip("A ship grabs the flag.")]
        [SerializeField] private SoundCue pickedUp;
        [Tooltip("The carrier lets go or is destroyed and the flag drops.")]
        [SerializeField] private SoundCue dropped;
        [Tooltip("The flag goes back to its base by itself or by a friendly touch.")]
        [SerializeField] private SoundCue returned;
        [Tooltip("A ship brings the flag home and scores.")]
        [SerializeField] private SoundCue captured;
        [Tooltip("The flag powers back on at its base after a capture.")]
        [SerializeField] private SoundCue respawned;
        [Tooltip("Loops while the flag is being carried.")]
        [SerializeField] private SoundCue carriedLoop;

        private FlagState m_Flag;
        private FlagPhase m_Previous;
        private SoundLoop m_Carried;
        private bool m_WasCaptured;

        private void Awake() => m_Flag = GetComponentInChildren<FlagState>(true);

        private void OnEnable()
        {
            if (m_Flag == null)
                return;
            m_Previous = m_Flag.Phase;
            m_Flag.PhaseChanged += OnPhaseChanged;
            m_Flag.Captured += OnCaptured;
        }

        private void OnDisable()
        {
            if (m_Flag != null)
            {
                m_Flag.PhaseChanged -= OnPhaseChanged;
                m_Flag.Captured -= OnCaptured;
            }
            m_Carried.Stop(0.05f);
        }

        private void OnCaptured(FlagState _, ShipMovement __) => m_WasCaptured = true;

        private void OnPhaseChanged(FlagPhase phase)
        {
            var previous = m_Previous;
            m_Previous = phase;
            if (phase != FlagPhase.Carried)
                m_Carried.Stop(0.15f);

            switch (phase)
            {
                case FlagPhase.Carried:
                    Sound.Player.Play(pickedUp, m_Flag.transform, this);
                    if (carriedLoop != null)
                        m_Carried = Sound.Player.StartLoop(carriedLoop, m_Flag.transform, this);
                    break;
                case FlagPhase.Dropped:
                    Sound.Player.Play(dropped, m_Flag.transform, this);
                    break;
                case FlagPhase.AtBase:
                    Sound.Player.Play(previous == FlagPhase.Respawning ? respawned : returned, m_Flag.transform, this);
                    break;
                case FlagPhase.Respawning:
                    // Captured is raised just before the phase changes.
                    if (m_WasCaptured)
                        Sound.Player.Play(captured, m_Flag.transform, this);
                    m_WasCaptured = false;
                    break;
            }
        }
    }
}
