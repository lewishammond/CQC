using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace CQC.Game.UI.InputGlyphs
{
    /// <summary>
    /// <see cref="PlayerInputGlyphText"/> for a single-player <see cref="EventSystem"/>: resolves tokens against the
    /// <see cref="InputSystemUIInputModule"/>'s actions, using the glyph set of the device that last drove those actions.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class EventSystemGlyphText : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [Tooltip("Leave empty to use EventSystem.current.")]
        [SerializeField] private EventSystem eventSystem;
        [SerializeField] private InputGlyphCatalog catalog;
        [TextArea]
        [SerializeField] private string template = "Press [Input:UI/Submit] to start";
        [SerializeField, SingleGlyphSet] private InputGlyphSet previewControllerType;

        private InputActionAsset actions;
        private InputGlyphSet currentSet = InputGlyphSet.None;

        /// <summary>The text with its [Input:Map/Action] tokens; setting it re-renders the glyphs.</summary>
        public string Template
        {
            get => template;
            set
            {
                if (template == value)
                    return;
                template = value;
                Refresh();
            }
        }

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            InputSystem.onActionChange += OnActionChange;
            currentSet = GetMostRecentGlyphSet();
            Refresh();
        }

        private void OnDisable()
        {
            ControlGlyphs.ControlsChanged -= Refresh;
            InputSystem.onActionChange -= OnActionChange;
        }

        private void OnValidate() => Refresh();

        public void Refresh()
        {
            if (text == null)
                return;

            actions = ResolveActions();
            InputGlyphSet set = GetDisplayedGlyphSet();
            if (!InputGlyphTextFormatter.TryGetAsset(template, actions, catalog, set, out var asset))
                return;

            text.spriteAsset = asset;
            text.text = InputGlyphTextFormatter.Replace(template, actions, catalog, set);
        }

        private InputActionAsset ResolveActions()
        {
            EventSystem system = eventSystem != null ? eventSystem : EventSystem.current;
            return system != null && system.TryGetComponent(out InputSystemUIInputModule module)
                ? module.actionsAsset
                : null;
        }

        private InputGlyphSet GetDisplayedGlyphSet()
        {
            if (ControlGlyphs.TryGetOverride(out InputGlyphSet forced))
            {
                foreach (InputGlyphSet set in InputGlyphSets.Enumerate(forced))
                    return set;
            }

            if (!Application.isPlaying && previewControllerType != InputGlyphSet.None)
                return previewControllerType;

            return currentSet != InputGlyphSet.None ? currentSet : InputGlyphSet.KeyboardMouse;
        }

        private void OnActionChange(object obj, InputActionChange change)
        {
            if (change != InputActionChange.ActionPerformed || obj is not InputAction action
                || actions == null || action.actionMap?.asset != actions)
            {
                return;
            }

            InputDevice device = action.activeControl?.device;
            if (device == null)
                return;

            InputGlyphSet set = PlayerInputGlyphResolver.GetGlyphSet(device);
            if (set == currentSet)
                return;

            currentSet = set;
            Refresh();
        }

        private static InputGlyphSet GetMostRecentGlyphSet()
        {
            InputDevice latest = null;
            foreach (InputDevice device in InputSystem.devices)
            {
                if (device is not (Keyboard or Mouse or Gamepad))
                    continue;

                if (latest == null || device.lastUpdateTime > latest.lastUpdateTime)
                    latest = device;
            }

            return latest == null ? InputGlyphSet.None : PlayerInputGlyphResolver.GetGlyphSet(latest);
        }
    }
}
