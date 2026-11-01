using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// A bed of background sound (space ambience). Lives on the GlobalAudio prefab so it plays in menus
    /// and matches alike. Add more of these (with other cues) for more layers.
    /// </summary>
    public sealed class AmbienceAudio : MonoBehaviour
    {
        [Tooltip("The looping ambience. Use a quiet, 'Heard Everywhere' loop cue.")]
        [SerializeField] private SoundCue bed;

        private SoundLoop m_Loop;

        private void OnDisable() => m_Loop.Stop(0.5f);

        // Restarts the bed if the voice was ever lost, so it can't silently disappear.
        private void Update()
        {
            if (bed != null && !m_Loop.IsPlaying)
                m_Loop = Sound.Player.StartLoop(bed, transform, this);
        }
    }
}
