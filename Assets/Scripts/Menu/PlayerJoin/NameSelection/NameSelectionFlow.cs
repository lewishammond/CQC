using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace CQC.Game.Menu.PlayerJoin.NameSelection
{
    /// <summary>
    /// Opens the name selection UI from the JoinUI ChangeName action and closes it again on the NameUI
    /// Confirm or Exit actions. Sits on the JoinUI root next to its PlayerInput. Each layout below it
    /// (JoinUI-1/2/4) has its own name selection panel: the one in the active layout is used, and the
    /// callsign being edited is kept here so it follows the player if the active layout changes mid-edit.
    /// </summary>
    public class NameSelectionFlow : MonoBehaviour
    {
        private const string JoinMap = "JoinUI";
        private const string NameMap = "NameUI";

        [SerializeField] private PlayerInput input;

        [Header("Events")]
        public UnityEvent onOpened;
        [Tooltip("Raised on Confirm with the chosen callsign, before the UI closes.")]
        public UnityEvent<string> onConfirmed;
        public UnityEvent onExited;

        public event Action Opened;
        public event Action<string> Confirmed;
        public event Action Exited;

        private InputAction changeName;
        private InputAction confirm;
        private InputAction exit;
        private CallsignLetterSelector active;

        // Callsign shown when the UI opens; only changes on Confirm, so Exit discards edits.
        private string committed;
        // The edit in progress, mirrored into whichever layout is active.
        private char[] editing;
        private int editingIndex;

        public bool IsOpen => active != null;

        public void SetDisplayedName(string name)
        {
            committed = name;
            if (active != null)
            {
                editing = committed.ToCharArray();
                editingIndex = 0;
                active.Apply(committed, editingIndex);
            }
        }

        private void OnEnable()
        {
            if (input == null)
                input = GetComponentInParent<PlayerInput>();

            // Looked up here, not in Awake: PlayerInput may swap in its own copy of the actions when it enables.
            changeName = input.actions[JoinMap + "/ChangeName"];
            confirm = input.actions[NameMap + "/Confirm"];
            exit = input.actions[NameMap + "/Exit"];

            changeName.performed += OnChangeName;
            confirm.performed += OnConfirm;
            exit.performed += OnExit;
        }

        private void OnDisable()
        {
            changeName.performed -= OnChangeName;
            confirm.performed -= OnConfirm;
            exit.performed -= OnExit;
        }

        private void LateUpdate()
        {
            // The active layout changed while open (e.g. player count changed), which hides the panel being edited.
            if (active != null && !active.PanelRoot.activeInHierarchy)
                MoveToActiveLayout();
        }

        private void OnChangeName(InputAction.CallbackContext context) => Open();
        private void OnConfirm(InputAction.CallbackContext context) => Confirm();
        private void OnExit(InputAction.CallbackContext context) => Exit();

        public void Open()
        {
            if (active != null)
                return;

            var selector = FindActiveSelector();
            if (selector == null)
                return;

            Show(selector);
            // Awake has run now, so the first layout to open can supply the starting callsign.
            committed ??= selector.GetCallsign();
            editing = committed.ToCharArray();
            editingIndex = 0;
            selector.Apply(committed, editingIndex);

            input.SwitchCurrentActionMap(NameMap);
            // ChangeName (D-pad Up) is also a ChangeLetter press; don't let it roll the first letter.
            selector.ConsumeCurrentInput();

            Opened?.Invoke();
            onOpened?.Invoke();
        }

        public void Confirm()
        {
            if (active == null)
                return;

            committed = new string(editing);

            // >>> Confirm-only logic goes here (or subscribe to Confirmed / onConfirmed). <<<

            Confirmed?.Invoke(committed);
            onConfirmed?.Invoke(committed);
            Close();
        }

        public void Exit()
        {
            if (active == null)
                return;

            Close();
            Exited?.Invoke();
            onExited?.Invoke();
        }

        private void Show(CallsignLetterSelector selector)
        {
            active = selector;
            active.PanelRoot.SetActive(true);
            active.LetterChanged += OnLetterChanged;
            active.SelectionChanged += OnSelectionChanged;
        }

        private void Hide()
        {
            active.LetterChanged -= OnLetterChanged;
            active.SelectionChanged -= OnSelectionChanged;
            // Also closes a panel in a hidden layout, so it isn't already open when that layout returns.
            active.PanelRoot.SetActive(false);
            active = null;
        }

        private void Close()
        {
            Hide();
            input.SwitchCurrentActionMap(JoinMap);
        }

        private void MoveToActiveLayout()
        {
            var next = FindActiveSelector();
            Hide();
            if (next == null)
            {
                input.SwitchCurrentActionMap(JoinMap);
                return;
            }

            Show(next);
            next.Apply(new string(editing), editingIndex);
            next.ConsumeCurrentInput();
        }

        private void OnLetterChanged(int index, char c)
        {
            if (index < editing.Length)
                editing[index] = c;
        }

        private void OnSelectionChanged(int index) => editingIndex = index;

        /// <summary>The name selection in the layout that is currently shown.</summary>
        private CallsignLetterSelector FindActiveSelector()
        {
            foreach (var selector in GetComponentsInChildren<CallsignLetterSelector>(true))
            {
                // Layout = the ancestor directly under this root.
                var layout = selector.transform;
                while (layout.parent != null && layout.parent != transform)
                    layout = layout.parent;

                if (layout.gameObject.activeInHierarchy)
                    return selector;
            }

            return null;
        }
    }
}
