using System;
using Game.Player;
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
        [Tooltip("Reports this player's open/closed name UI state so PlayerLeaveMonitor doesn't remove them while it's open.")]
        [SerializeField] private PlayerReadyManager readyManager;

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
            // JoinUI views are instantiated at runtime (PersistentJoinUiManager.CreateView), so this prefab
            // can't hold a serialized reference to the scene's manager and it isn't an ancestor of this
            // component either - it has to be found in the scene, same as ReadyUp does.
            if (readyManager == null)
                readyManager = FindAnyObjectByType<PlayerReadyManager>();

            // Looked up here, not in Awake: PlayerInput may swap in its own copy of the actions when it enables.
            changeName = input.actions[JoinMap + "/ChangeName"];
            confirm = input.actions[NameMap + "/Confirm"];
            exit = input.actions[NameMap + "/Exit"];

            changeName.performed += HandleChangeName;
            confirm.performed += HandleConfirm;
            exit.performed += HandleExit;
        }

        private void OnDisable()
        {
            changeName.performed -= HandleChangeName;
            confirm.performed -= HandleConfirm;
            exit.performed -= HandleExit;

            // Belt-and-braces: if this is disabled while open (e.g. the player is being removed for another
            // reason), make sure the reported state doesn't get stuck open.
            if (active != null)
                SetNameUiOpenState(false);
        }

        private void LateUpdate()
        {
            // The active layout changed while open (e.g. player count changed), which hides the panel being edited.
            if (active != null && !active.PanelRoot.activeInHierarchy)
                MoveToActiveLayout();
        }

        private void HandleChangeName(InputAction.CallbackContext context) => Open();
        private void HandleConfirm(InputAction.CallbackContext context) => Confirm();
        private void HandleExit(InputAction.CallbackContext context) => Exit();

        public void Open()
        {
            if (active != null)
                return;

            // Ready players are locked in; they must un-ready before renaming.
            if (readyManager != null)
            {
                var joinUi = GetComponentInParent<PlayerJoinUI>();
                if (joinUi != null && readyManager.IsReady(joinUi.Player))
                    return;
            }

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

            // Exit shares a binding with the global Leave action. Stamp the guard BEFORE closing, because
            // closing clears the name-UI-open state: if the Leave callback runs after this one, that state
            // is gone and this stamp is the only thing keeping the player from being removed.
            ConsumeLeave();

            Close();
            Exited?.Invoke();
            onExited?.Invoke();
        }

        /// <summary>
        /// Marks this player's Leave input as already handled this frame, so PlayerLeaveMonitor's global
        /// Leave action doesn't also remove them. Independent of callback order, and of any other component.
        /// </summary>
        private void ConsumeLeave()
        {
            if (readyManager == null)
                return;

            var joinUi = GetComponentInParent<PlayerJoinUI>();
            if (joinUi != null && joinUi.Player != null)
                readyManager.ConsumeLeave(joinUi.Player);
        }

        private void Show(CallsignLetterSelector selector)
        {
            active = selector;
            active.PanelRoot.SetActive(true);
            active.LetterChanged += OnLetterChanged;
            active.SelectionChanged += OnSelectionChanged;
            SetNameUiOpenState(true);
        }

        private void Hide()
        {
            active.LetterChanged -= OnLetterChanged;
            active.SelectionChanged -= OnSelectionChanged;
            // Also closes a panel in a hidden layout, so it isn't already open when that layout returns.
            active.PanelRoot.SetActive(false);
            active = null;
            SetNameUiOpenState(false);
        }

        /// <summary>
        /// Reports this player's name UI open/closed state into PlayerReadyManager, in the Registration
        /// assembly, which PlayerLeaveMonitor consults before removing a player - since PlayerLeaveMonitor
        /// (also in Registration) cannot reference this type directly without an asmdef cycle.
        /// </summary>
        private void SetNameUiOpenState(bool open)
        {
            if (readyManager == null)
                return;

            var joinUi = GetComponentInParent<PlayerJoinUI>();
            if (joinUi == null || joinUi.Player == null)
                return;

            readyManager.SetNameUiOpen(joinUi.Player, open);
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
