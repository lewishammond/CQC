using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Sounds for every menu without touching any menu code: it watches the UI event system. Moving the
    /// selection ticks, Submit confirms, Cancel goes back. Lives on the GlobalAudio prefab. Menus that
    /// need their own sounds (callsign letters, a slider step...) can get a small hook of their own.
    /// </summary>
    public sealed class MenuAudio : MonoBehaviour
    {
        [Tooltip("The selection moved to another control.")]
        [SerializeField] private SoundCue move;
        [Tooltip("Submit pressed on a control.")]
        [SerializeField] private SoundCue confirm;
        [Tooltip("Cancel / back pressed.")]
        [SerializeField] private SoundCue back;
        [Tooltip("Ignore selection changes for this long after a scene loads (the first control being selected).")]
        [SerializeField, Min(0f)] private float quietAfterSceneLoad = 0.4f;

        private GameObject m_Selected;
        private float m_QuietUntil;
        private InputSystemUIInputModule m_Module;
        private InputAction m_Submit;
        private InputAction m_Cancel;

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            m_QuietUntil = Time.unscaledTime + quietAfterSceneLoad;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Unbind();
        }

        private void OnSceneLoaded(Scene _, LoadSceneMode __) => m_QuietUntil = Time.unscaledTime + quietAfterSceneLoad;

        private void Update()
        {
            var events = EventSystem.current;
            // Each menu scene has its own event system; follow whichever is current.
            var module = events != null ? events.currentInputModule as InputSystemUIInputModule : null;
            if (module != m_Module)
                Bind(module);
            if (events == null)
                return;

            var selected = events.currentSelectedGameObject;
            if (selected != m_Selected)
            {
                m_Selected = selected;
                if (selected != null && Time.unscaledTime >= m_QuietUntil)
                    Sound.Player.Play(move, Vector2.zero, this);
            }
        }

        // Submit/Cancel are caught from the action callbacks (during the input update, before any menu reacts),
        // so a menu that deselects or leaves the scene on the same press can't swallow the sound.
        private void Bind(InputSystemUIInputModule module)
        {
            Unbind();
            m_Module = module;
            if (module == null)
                return;
            m_Submit = module.submit != null ? module.submit.action : null;
            m_Cancel = module.cancel != null ? module.cancel.action : null;
            if (m_Submit != null)
                m_Submit.performed += OnSubmit;
            if (m_Cancel != null)
                m_Cancel.performed += OnCancel;
        }

        private void Unbind()
        {
            if (m_Submit != null)
                m_Submit.performed -= OnSubmit;
            if (m_Cancel != null)
                m_Cancel.performed -= OnCancel;
            m_Submit = m_Cancel = null;
            m_Module = null;
        }

        private void OnSubmit(InputAction.CallbackContext _)
        {
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null)
                Sound.Player.Play(confirm, Vector2.zero, this);
        }

        private void OnCancel(InputAction.CallbackContext _) => Sound.Player.Play(back, Vector2.zero, this);
    }
}
