using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Menu.PlayerJoin.NameSelection
{
    /// <summary>
    /// Moves the selection between the callsign's letters with the NameUI Navigate axis (Left/Right).
    /// The selected letter is highlighted and is the only one that responds to ChangeLetter.
    /// </summary>
    public class CallsignLetterSelector : MonoBehaviour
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

        private InputAction navigate;
        private int selectedIndex;
        private int heldSign;
        private float nextRepeatTime;
        private bool started;

        private void Awake()
        {
            if (input == null)
                input = GetComponentInParent<PlayerInput>();
            navigate = input.actions["Navigate"];

            if (letters == null || letters.Length == 0)
                letters = GetComponentsInChildren<LetterFlicker>(true);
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

        private void Move(int sign)
        {
            var next = Mathf.Clamp(selectedIndex + sign, 0, letters.Length - 1);
            if (next == selectedIndex)
                return;

            selectedIndex = next;
            ApplySelection();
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
