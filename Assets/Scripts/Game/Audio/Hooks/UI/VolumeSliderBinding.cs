using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Drop this on any uGUI Slider (range 0-1) to make it a volume slider. It shows the current volume,
    /// changes it as the slider moves and saves it when the slider is released or the screen closes.
    /// </summary>
    [RequireComponent(typeof(Slider))]
    public sealed class VolumeSliderBinding : MonoBehaviour, IPointerUpHandler, IDeselectHandler
    {
        [SerializeField] private VolumeChannel channel = VolumeChannel.Master;

        private Slider m_Slider;
        private bool m_Dirty;

        private void Awake() => m_Slider = GetComponent<Slider>();

        private void OnEnable()
        {
            m_Slider.SetValueWithoutNotify(AudioVolumes.Get(channel));
            m_Slider.onValueChanged.AddListener(OnChanged);
        }

        private void OnDisable()
        {
            m_Slider.onValueChanged.RemoveListener(OnChanged);
            Save();
        }

        private void OnChanged(float value)
        {
            AudioVolumes.Set(channel, value);
            m_Dirty = true;
        }

        public void OnPointerUp(PointerEventData eventData) => Save();
        public void OnDeselect(BaseEventData eventData) => Save();

        private void Save()
        {
            if (!m_Dirty)
                return;
            m_Dirty = false;
            AudioVolumes.Save();
        }
    }
}
