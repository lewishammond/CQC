using CQC.Game.Destruction;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Sounds for a prop whose pixels get shot away (asteroids, cargo, wreckage). Put it on the prop
    /// prefab; rock and metal props just use different cues. Chips play often, so keep that cue short
    /// and give it a Min Gap.
    /// </summary>
    public sealed class DestructionAudio : MonoBehaviour
    {
        [Tooltip("Material is chipped away. Plays under sustained fire; set a Min Gap on the cue.")]
        [SerializeField] private SoundCue chip;
        [Tooltip("A chunk is cut off and breaks free.")]
        [SerializeField] private SoundCue severed;

        private DestructionObject m_Object;

        private void Awake() => m_Object = GetComponentInChildren<DestructionObject>(true);

        private void OnEnable()
        {
            if (m_Object == null)
                return;
            m_Object.Chipped += OnChipped;
            m_Object.Severed += OnSevered;
        }

        private void OnDisable()
        {
            if (m_Object == null)
                return;
            m_Object.Chipped -= OnChipped;
            m_Object.Severed -= OnSevered;
        }

        private void OnChipped(DestructionObject _)
        {
            if (chip != null)
                Sound.Player.Play(chip, (Vector2)m_Object.transform.position, this);
        }

        private void OnSevered(DestructionObject _)
        {
            if (severed != null)
                Sound.Player.Play(severed, (Vector2)m_Object.transform.position, this);
        }
    }
}
