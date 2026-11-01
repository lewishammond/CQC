using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Menu.PlayerJoin.NameSelection
{
    /// <summary>
    /// Moves the selection between the callsign's letters with the NameUI Navigate axis (Left/Right).
    /// The selected letter is highlighted and is the only one that responds to ChangeLetter.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class CallsignLetterSelector : MonoBehaviour
    {
        [SerializeField] private PlayerInput input;
        [Tooltip("Letters from left to right. Collected from children if left empty.")]
        [SerializeField] private LetterFlicker[] letters;
        [SerializeField] private Color selectedColor = new Color32(0x73, 0xF2, 0xD9, 0xFF);
        [SerializeField] private Color deselectedColor = new Color32(0xC7, 0xE0, 0xE3, 0xFF);
        [Tooltip("Fill colour of the arrows on letters that are not selected.")]
        [SerializeField] private Color deselectedArrowColor = new Color32(0x75, 0x75, 0x75, 0xFF);
        [Tooltip("Axis magnitude needed to count as held.")]
        [SerializeField, Range(0.05f, 1f)] private float deadzone = 0.5f;
        [Tooltip("Pause after the first move before repeating starts.")]
        [SerializeField, Min(0f)] private float repeatDelay = 0.4f;
        [SerializeField, Min(0.01f)] private float repeatInterval = 0.15f;

        [Tooltip("The object that is toggled to open/close this name selection. Defaults to this object's parent (Name).")]
        [SerializeField] private GameObject panelRoot;

        private InputAction navigate;
        private int selectedIndex;
        private int heldSign;
        private float nextRepeatTime;
        private bool started;

        public GameObject PanelRoot => panelRoot != null ? panelRoot : transform.parent.gameObject;

        /// <summary>Raised when input moves the selection to another letter.</summary>
        public event Action<int> SelectionChanged;

        /// <summary>Any selector moved its cursor (for feedback listeners).</summary>
        public static event Action AnyCursorMoved;

        /// <summary>Any selector changed a letter.</summary>
        public static event Action AnyLetterChanged;

        /// <summary>Raised when input rolls a letter (index, new character).</summary>
        public event Action<int, char> LetterChanged;

        private void Awake()
        {
            if (input == null)
                input = GetComponentInParent<PlayerInput>();
            // Map-qualified: the UI map also has a Navigate action, which a bare name would resolve to first.
            navigate = input.actions["NameUI/Navigate"];

            if (letters == null || letters.Length == 0)
                letters = GetComponentsInChildren<LetterFlicker>(true);

            for (var i = 0; i < letters.Length; i++)
            {
                var index = i;
                letters[i].CharChanged += c => { LetterChanged?.Invoke(index, c); AnyLetterChanged?.Invoke(); };
            }
        }

        private void Start()
        {
            // Letters build their runtime state in Awake, so apply the initial highlight once they are all ready.
            started = true;
            ApplySelection();
        }

        private void OnEnable()
        {
            heldSign = 0;
            if (started)
                ApplySelection();
        }

        /// <summary>
        /// Makes the selected letter ignore ChangeLetter until released, consuming the press that opened this panel
        /// (JoinUI/ChangeName is D-pad Up, which ChangeLetter also reads).
        /// </summary>
        public void ConsumeCurrentInput() => letters[selectedIndex].WaitForRelease();

        private void Update()
        {
            var value = navigate.ReadValue<float>();
            var sign = Mathf.Abs(value) >= deadzone ? (int)Mathf.Sign(value) : 0;
            var now = Time.unscaledTime;

            if (sign != heldSign)
            {
                heldSign = sign;
                if (sign == 0)
                    return;

                nextRepeatTime = now + repeatDelay;
                Move(sign);
            }
            else if (sign != 0 && now >= nextRepeatTime)
            {
                nextRepeatTime = now + repeatInterval;
                Move(sign);
            }
        }

        /// <summary>The callsign currently shown, read left to right.</summary>
        public string GetCallsign()
        {
            var chars = new char[letters.Length];
            for (var i = 0; i < letters.Length; i++)
                chars[i] = letters[i].CurrentChar;
            return new string(chars);
        }

        /// <summary>
        /// Shows <paramref name="callsign"/> and selects the letter at <paramref name="index"/> without raising events,
        /// so another layout's state can be mirrored. Needs the selector to have awoken (panel activated).
        /// </summary>
        public void Apply(string callsign, int index)
        {
            for (var i = 0; i < letters.Length && i < callsign.Length; i++)
                letters[i].SetChar(callsign[i]);

            selectedIndex = Mathf.Clamp(index, 0, letters.Length - 1);
            ApplySelection();
        }

        private void Move(int sign)
        {
            var next = Mathf.Clamp(selectedIndex + sign, 0, letters.Length - 1);
            if (next == selectedIndex)
                return;

            selectedIndex = next;
            ApplySelection();
            SelectionChanged?.Invoke(selectedIndex);
            AnyCursorMoved?.Invoke();
        }

        private void ApplySelection()
        {
            for (var i = 0; i < letters.Length; i++)
            {
                var selected = i == selectedIndex;
                letters[i].SetSelected(selected, selected ? selectedColor : deselectedColor, deselectedArrowColor);
            }
        }
    }
}
