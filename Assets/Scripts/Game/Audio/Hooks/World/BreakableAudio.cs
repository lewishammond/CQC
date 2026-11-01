using CQC.Game.Fracture;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>Sound for a prop that shatters into fragments. Put it on the prop prefab (next to the BreakableObject).</summary>
    public sealed class BreakableAudio : MonoBehaviour
    {
        [Tooltip("The prop shatters.")]
        [SerializeField] private SoundCue broken;

        private BreakableObject m_Object;
        private Vector2 m_LastPosition;

        private void Awake() => m_Object = GetComponentInChildren<BreakableObject>(true);

        private void OnEnable()
        {
            if (m_Object != null)
                m_Object.Broken += OnBroken;
        }

        private void OnDisable()
        {
            if (m_Object != null)
                m_Object.Broken -= OnBroken;
        }

        private void LateUpdate()
        {
            // The original may be destroyed on break, so remember where it was.
            if (m_Object != null)
                m_LastPosition = m_Object.transform.position;
        }

        private void OnBroken(BreakableObject _, FractureBreakResult __) => Sound.Player.Play(broken, m_LastPosition, this);
    }
}
