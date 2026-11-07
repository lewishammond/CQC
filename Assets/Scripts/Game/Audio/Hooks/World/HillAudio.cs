using CQC.Game.GameModes;
using CQC.Game.Props.Hill;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Sounds for a King of the Hill zone. Put it on the HillZone prefab (next to the HillZone). Listens to
    /// <see cref="HillZone.StatusChanged"/>; loops <see cref="holdLoop"/> while one scorer holds the hill.
    /// </summary>
    public sealed class HillAudio : MonoBehaviour
    {
        [Tooltip("This hill was picked as the next hill (shown, still locked).")]
        [SerializeField] private SoundCue activated;
        [Tooltip("The activation delay ended: the hill scores from now on.")]
        [SerializeField] private SoundCue live;
        [Tooltip("A pilot or team is now alone in the hill and scoring.")]
        [SerializeField] private SoundCue captured;
        [Tooltip("Rivals are inside together; nobody scores.")]
        [SerializeField] private SoundCue contested;
        [Tooltip("The hill emptied after being held or contested.")]
        [SerializeField] private SoundCue lost;
        [Tooltip("The hill was scored out and closes; another one is about to open.")]
        [SerializeField] private SoundCue moving;
        [Tooltip("Loops while someone holds the hill.")]
        [SerializeField] private SoundCue holdLoop;

        private HillZone m_Hill;
        private SoundLoop m_Hold;

        private void Awake()
        {
            m_Hill = GetComponentInParent<HillZone>();
            if (m_Hill == null)
                m_Hill = GetComponentInChildren<HillZone>(true);
        }

        private void OnEnable()
        {
            if (m_Hill != null)
                m_Hill.StatusChanged += OnStatusChanged;
        }

        private void OnDisable()
        {
            if (m_Hill != null)
                m_Hill.StatusChanged -= OnStatusChanged;
            m_Hold.Stop(0.05f);
        }

        private void OnStatusChanged(HillZone hill, HillStatus status)
        {
            Transform at = hill.transform;
            if (status != HillStatus.Captured)
                m_Hold.Stop(0.15f);

            switch (status)
            {
                case HillStatus.Activated:
                    Sound.Player.Play(activated, at, this);
                    break;
                case HillStatus.Live:
                    Sound.Player.Play(live, at, this);
                    break;
                case HillStatus.Captured:
                    Sound.Player.Play(captured, at, this);
                    m_Hold.Stop(0.05f);
                    if (holdLoop != null)
                        m_Hold = Sound.Player.StartLoop(holdLoop, at, this);
                    break;
                case HillStatus.Contested:
                    Sound.Player.Play(contested, at, this);
                    break;
                case HillStatus.Neutral:
                    Sound.Player.Play(lost, at, this);
                    break;
                case HillStatus.Moving:
                    Sound.Player.Play(moving, at, this);
                    break;
            }
        }
    }
}
