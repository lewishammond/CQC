using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CQC.Game.Menu.GameModeSelect;
using CQC.Game.UI.TextInput;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using CQC.Game.Localization;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlaylistMenu
{
    /// <summary>
    /// In-game keyboard used when no platform keyboard (Steam Big Picture / Deck) is available. Gamepad: navigate the
    /// keys, Submit types, Backspace (X) deletes, Space (Y) adds a space, Cancel (B) backs out, DONE confirms.
    /// Typing on a physical keyboard works at any time: Enter confirms, Escape cancels.
    /// Registers itself with <see cref="TextInputService"/> while enabled.
    /// </summary>
    [AddComponentMenu("CQC/Menu/On-Screen Keyboard")]
    public sealed class OnScreenKeyboard : MonoBehaviour, ITextInputProvider
    {
        private const string ShiftKey = "SHIFT";
        private const string SpaceKey = "SPACE";
        private const string DeleteKey = "DEL";
        private const string DoneKey = "DONE";

        [Header("Parts")]
        [SerializeField, Tooltip("Shown while a request is open.")] private GameObject panel;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text field;
        [SerializeField, Tooltip("Shows how many characters are left. Optional.")] private TMP_Text counter;
        [SerializeField, Tooltip("Themed key; its label is replaced per key.")] private GameModeSelectButton keyPrefab;
        [SerializeField, Tooltip("Character keys; a GridLayoutGroup with a fixed column count works best.")]
        private RectTransform keyGrid;
        [SerializeField, Tooltip("Shift, Space, Delete and Done.")] private RectTransform actionRow;

        [Header("Layout")]
        [SerializeField] private string[] rows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL'", "ZXCVBNM-!&" };
        [SerializeField, Tooltip("Characters a physical keyboard may also type, besides letters and digits.")]
        private string extraCharacters = " '-!&.";
        [SerializeField] private string caret = "_";

        [Header("Labels")]
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString shiftLabelText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString spaceLabelText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString deleteLabelText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString doneLabelText = new();
        [SerializeField, Tooltip("Character counter. {0} is the length, {1} the maximum. Edit the text in the UI string table.")]
        private LocalizedString counterFormatText = new();
        [SerializeField, Min(0.05f)] private float caretBlinkInterval = 0.5f;

        [Header("Input")]
        [SerializeField, Tooltip("UI/AddMore (X): backspace.")] private InputActionReference backspaceAction;
        [SerializeField, Tooltip("UI/Save (Y): space.")] private InputActionReference spaceAction;

        private readonly StringBuilder m_Text = new();
        private readonly List<GameModeSelectButton> m_CharacterKeys = new();
        private readonly Dictionary<GameModeSelectButton, string> m_KeyValues = new();
        private TaskCompletionSource<TextInputResult?> m_Pending;
        private GameObject m_LastSelected;
        private int m_MaxLength;
        private bool m_Shift;
        private bool m_ShiftLocked;
        private bool m_Built;
        private int m_OpenedFrame;

        public bool IsOpen => m_Pending != null;

        public bool IsAvailable => isActiveAndEnabled && !IsOpen;

        private void Awake()
        {
            if (panel != null)
                panel.SetActive(false);
        }

        private void OnEnable() => TextInputService.Register(this, TextInputService.InGamePriority);

        private void OnDisable()
        {
            TextInputService.Unregister(this);
            Finish(TextInputResult.Cancelled);
        }

        public async Task<TextInputResult?> RequestAsync(TextInputRequest request, CancellationToken cancellationToken)
        {
            if (IsOpen)
                return null;

            BuildKeys();
            m_Pending = new TaskCompletionSource<TextInputResult?>();
            m_MaxLength = request.MaxLength;
            m_Text.Clear().Append(request.InitialText.Length > m_MaxLength ? request.InitialText.Substring(0, m_MaxLength) : request.InitialText);
            m_Shift = m_Text.Length == 0;
            m_ShiftLocked = false;
            m_OpenedFrame = Time.frameCount;
            if (title != null)
                title.text = request.Title;
            if (panel != null)
                panel.SetActive(true);
            RefreshKeys();
            RefreshField();

            var es = EventSystem.current;
            m_LastSelected = es != null ? es.currentSelectedGameObject : null;
            SelectFirstKey();

            Bind(backspaceAction, OnBackspaceAction);
            Bind(spaceAction, OnSpaceAction);
            if (Keyboard.current != null)
                Keyboard.current.onTextInput += OnTextInput;

            using (cancellationToken.Register(() => Finish(TextInputResult.Cancelled)))
                return await m_Pending.Task;
        }

        private void Update()
        {
            if (!IsOpen)
                return;

            // The button press that opened the keyboard is ignored so it can't also type or confirm.
            if (Time.frameCount == m_OpenedFrame)
                return;

            var keyboard = Keyboard.current;
            if (keyboard != null) {
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) {
                    Finish(new TextInputResult(true, m_Text.ToString()));
                    return;
                }
                if (keyboard.escapeKey.wasPressedThisFrame) {
                    Finish(TextInputResult.Cancelled);
                    return;
                }
                if (keyboard.backspaceKey.wasPressedThisFrame)
                    Backspace();
            }

            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == null) {
                // Typing cleared focus, so no key is there to take Cancel (B); back out here like Escape does.
                var gamepad = Gamepad.current;
                if (gamepad != null && gamepad.buttonEast.wasPressedThisFrame) {
                    Finish(TextInputResult.Cancelled);
                    return;
                }
                if (GamepadNavigated())
                    SelectFirstKey();
            }

            RefreshField();
        }

        private void BuildKeys()
        {
            if (m_Built || keyPrefab == null)
                return;
            m_Built = true;

            foreach (var row in rows) {
                foreach (char c in row)
                    m_CharacterKeys.Add(CreateKey(keyGrid, c.ToString()));
            }
            CreateKey(actionRow, ShiftKey, shiftLabelText.Resolve());
            CreateKey(actionRow, SpaceKey, spaceLabelText.Resolve());
            CreateKey(actionRow, DeleteKey, deleteLabelText.Resolve());
            CreateKey(actionRow, DoneKey, doneLabelText.Resolve());

            if (keyGrid != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(keyGrid);
            if (actionRow != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(actionRow);
        }

        private GameModeSelectButton CreateKey(RectTransform parent, string value, string label = null)
        {
            var key = Instantiate(keyPrefab, parent != null ? parent : (RectTransform)transform);
            key.name = $"Key {value}";
            key.SetContent(label ?? value, null);
            key.Locked = false;
            key.Submitted += OnKeySubmitted;
            key.Cancelled += OnKeyCancelled;
            m_KeyValues[key] = value;
            return key;
        }

        private void OnKeySubmitted(GameModeSelectButton key)
        {
            if (!IsOpen || Time.frameCount == m_OpenedFrame || !m_KeyValues.TryGetValue(key, out var value))
                return;
            // Enter on a physical keyboard confirms (see Update) rather than pressing the selected key.
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                return;

            switch (value) {
                case ShiftKey:
                    // Tap for one capital, tap again to lock, third tap releases.
                    if (!m_Shift)
                        m_Shift = true;
                    else if (!m_ShiftLocked)
                        m_ShiftLocked = true;
                    else
                        m_Shift = m_ShiftLocked = false;
                    RefreshKeys();
                    break;
                case SpaceKey:
                    Type(' ');
                    break;
                case DeleteKey:
                    Backspace();
                    break;
                case DoneKey:
                    Finish(new TextInputResult(true, m_Text.ToString()));
                    break;
                default:
                    Type(value[0]);
                    break;
            }
        }

        private void OnKeyCancelled(GameModeSelectButton _)
        {
            if (Time.frameCount != m_OpenedFrame)
                Finish(TextInputResult.Cancelled);
        }

        private void OnBackspaceAction(InputAction.CallbackContext _)
        {
            if (Time.frameCount != m_OpenedFrame)
                Backspace();
        }

        private void OnSpaceAction(InputAction.CallbackContext _)
        {
            if (Time.frameCount != m_OpenedFrame)
                Type(' ');
        }

        // Physical keyboard typing. Selection is dropped so letters bound to UI/Navigate (WASD) don't move it and
        // Enter confirms instead of pressing the selected key; any gamepad input brings the selection back.
        private void OnTextInput(char c)
        {
            if (!IsOpen || char.IsControl(c) || Time.frameCount == m_OpenedFrame)
                return;
            if (!char.IsLetterOrDigit(c) && extraCharacters.IndexOf(c) < 0)
                return;

            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null)
                es.SetSelectedGameObject(null);
            Append(c);
        }

        private void Type(char c)
        {
            if (char.IsLetter(c))
                c = m_Shift ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c);
            Append(c);
            if (m_Shift && !m_ShiftLocked && char.IsLetter(c)) {
                m_Shift = false;
                RefreshKeys();
            }
        }

        private void Append(char c)
        {
            if (m_Text.Length >= m_MaxLength)
                return;
            // No leading or doubled spaces.
            if (c == ' ' && (m_Text.Length == 0 || m_Text[m_Text.Length - 1] == ' '))
                return;
            m_Text.Append(c);
            if (c == ' ' && !m_ShiftLocked) {
                m_Shift = true;
                RefreshKeys();
            }
            RefreshField();
        }

        private void Backspace()
        {
            if (m_Text.Length == 0)
                return;
            m_Text.Length--;
            RefreshField();
        }

        private void Finish(TextInputResult result)
        {
            var pending = m_Pending;
            if (pending == null)
                return;
            m_Pending = null;

            Unbind(backspaceAction, OnBackspaceAction);
            Unbind(spaceAction, OnSpaceAction);
            if (Keyboard.current != null)
                Keyboard.current.onTextInput -= OnTextInput;
            if (panel != null)
                panel.SetActive(false);

            var es = EventSystem.current;
            if (es != null && m_LastSelected != null)
                es.SetSelectedGameObject(m_LastSelected);

            pending.TrySetResult(result);
        }

        private void RefreshKeys()
        {
            foreach (var key in m_CharacterKeys) {
                string value = m_KeyValues[key];
                key.SetContent(m_Shift ? value.ToUpperInvariant() : value.ToLowerInvariant(), null);
            }
        }

        private void RefreshField()
        {
            if (field != null) {
                // The caret is always laid out and only faded, so blinking never changes the text's size or position.
                bool caretOn = m_Text.Length < m_MaxLength && Mathf.Repeat(Time.unscaledTime, caretBlinkInterval * 2f) < caretBlinkInterval;
                field.text = caretOn ? $"{m_Text}{caret}" : $"{m_Text}<alpha=#00>{caret}</alpha>";
            }
            if (counter != null)
                counter.text = counterFormatText.Resolve(m_Text.Length, m_MaxLength);
        }

        private void SelectFirstKey()
        {
            var es = EventSystem.current;
            if (es != null && m_CharacterKeys.Count > 0)
                es.SetSelectedGameObject(m_CharacterKeys[Mathf.Min(10, m_CharacterKeys.Count - 1)].gameObject);
        }

        private static bool GamepadNavigated()
        {
            var gamepad = Gamepad.current;
            return gamepad != null && (gamepad.dpad.ReadValue().sqrMagnitude > 0.25f
                                       || gamepad.leftStick.ReadValue().sqrMagnitude > 0.25f
                                       || gamepad.buttonSouth.wasPressedThisFrame);
        }

        private static void Bind(InputActionReference reference, Action<InputAction.CallbackContext> callback)
        {
            var action = reference != null ? reference.action : null;
            if (action == null)
                return;
            action.performed += callback;
            action.Enable();
        }

        private static void Unbind(InputActionReference reference, Action<InputAction.CallbackContext> callback)
        {
            var action = reference != null ? reference.action : null;
            if (action == null)
                return;
            action.performed -= callback;
        }
    }
}
