using TMPro;
using CQC.Game.Localization;
using UnityEngine;
using UnityEngine.Localization;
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
        [SerializeField, Tooltip("Text with [Input:Map/Action] tokens. Edit the text in the UI string table.")]
        private LocalizedString templateText = new();
        [SerializeField, SingleGlyphSet] private InputGlyphSet previewControllerType;

        private InputActionAsset actions;
        private InputGlyphSet currentSet = InputGlyphSet.None;

        /// <summary>The text with its [Input:Map/Action] tokens; setting it re-renders the glyphs.</summary>
        /// <remarks>Setting it overrides the table entry; callers pass text they resolved from a table themselves.</remarks>
        public string Template
        {
            get => m_TemplateOverride ?? templateText.Resolve();
            set
            {
                if (m_TemplateOverride == value)
                    return;
                m_TemplateOverride = value;
                Refresh();
            }
        }

        private string m_TemplateOverride;

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            LocaleEvents.Changed += Refresh;
            InputSystem.onActionChange += OnActionChange;
            currentSet = GetMostRecentGlyphSet();
            Refresh();
        }

        private void OnDisable()
        {
            ControlGlyphs.ControlsChanged -= Refresh;
            LocaleEvents.Changed -= Refresh;
            InputSystem.onActionChange -= OnActionChange;
        }

        private void OnValidate() => Refresh();

        public void Refresh()
        {
            if (text == null)
                return;

            actions = ResolveActions();
            InputGlyphSet set = GetDisplayedGlyphSet();
            string current = Template;
            if (!InputGlyphTextFormatter.TryGetAsset(current, actions, catalog, set, out var asset))
                return;

            text.spriteAsset = asset;
            text.text = InputGlyphTextFormatter.Replace(current, actions, catalog, set);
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
