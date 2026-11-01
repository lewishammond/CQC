using System;
using System.Text;
using CQC.Game.Localization;
using CQC.Game.Player.Names;
using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.BotSetup
{
    /// <summary>
    /// A team's name plate at the top of its Roster column. Focused like a menu row; Submit opens a letter roller on the
    /// name, like callsign entry on the join screen: Up/Down rolls the selected letter, Left/Right moves between letters
    /// (growing the name up to <see cref="maxLength"/>), Submit keeps the new name and Cancel throws it away.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Roster Team Header")]
    public sealed class RosterTeamHeader : Selectable, ISubmitHandler, ICancelHandler
    {
        [SerializeField] private Image plate;
        [SerializeField, Tooltip("Strip down the left edge in the team's colour.")] private Image accent;
        [SerializeField, Tooltip("Small line above the name, e.g. TEAM 1.")] private TMP_Text tagLabel;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField, Tooltip("Letters a name may use; a space is always allowed too.")]
        private FontValidCharactersSet validCharacters;
        [SerializeField, Min(1)] private int maxLength = 12;

        [Header("Colours")]
        [SerializeField, Tooltip("No plate until focused: renaming is optional, so the name reads as a plain column heading.")]
        private Color idlePlate = new(Superficial35Palette.Ink.r, Superficial35Palette.Ink.g, Superficial35Palette.Ink.b, 0f);
        [SerializeField] private Color idleName = Superficial35Palette.White;
        [SerializeField] private Color focusedPlate = Superficial35Palette.Cyan;
        [SerializeField] private Color focusedText = Superficial35Palette.Black;
        [SerializeField, Tooltip("Plate while renaming; dark like the join screen's callsign letters.")]
        private Color editingPlate = Superficial35Palette.Black;
        [SerializeField] private Color editingText = Superficial35Palette.Ice;
        [SerializeField, Tooltip("The letter Up/Down rolls.")] private Color editingSelected = Superficial35Palette.Cyan;

        public event Action<RosterTeamHeader> Focused;
        public event Action<RosterTeamHeader> Cancelled;
        /// <summary>Raised when renaming starts (true) and ends (false).</summary>
        public event Action<RosterTeamHeader, bool> EditingChanged;
        /// <summary>Raised with the trimmed new name when a rename is kept.</summary>
        public event Action<RosterTeamHeader, string> Renamed;

        private readonly StringBuilder m_Buffer = new();
        private readonly StringBuilder m_Display = new();
        private Color m_Accent;
        private string m_Name = string.Empty;
        private int m_Cursor;
        private bool m_Focused;

        public bool IsEditing { get; private set; }

        public void Set(string tagText, string teamName, Color teamColor)
        {
            m_Accent = teamColor;
            m_Name = teamName ?? string.Empty;
            if (tagLabel != null)
                tagLabel.text = tagText;
            if (!IsEditing)
                Apply();
        }

        public void BeginEdit()
        {
            if (IsEditing || !IsActive() || !IsInteractable())
                return;
            m_Buffer.Clear();
            foreach (char c in m_Name.ToUpperInvariant()) {
                if (m_Buffer.Length >= maxLength)
                    break;
                m_Buffer.Append(IsAllowed(c) ? c : ' ');
            }
            if (m_Buffer.Length == 0)
                m_Buffer.Append(FirstLetter());
            m_Cursor = 0;
            IsEditing = true;
            Apply();
            EditingChanged?.Invoke(this, true);
        }

        /// <summary>Ends renaming; <paramref name="keep"/> raises <see cref="Renamed"/> with the new name.</summary>
        public void EndEdit(bool keep)
        {
            if (!IsEditing)
                return;
            IsEditing = false;
            string result = m_Buffer.ToString().Trim();
            Apply();
            EditingChanged?.Invoke(this, false);
            if (keep)
                Renamed?.Invoke(this, result);
        }

        public override void OnMove(AxisEventData eventData)
        {
            if (!IsEditing) {
                base.OnMove(eventData);
                return;
            }
            switch (eventData.moveDir) {
                case MoveDirection.Up: Roll(1); break;
                case MoveDirection.Down: Roll(-1); break;
                case MoveDirection.Left: MoveCursor(-1); break;
                case MoveDirection.Right: MoveCursor(1); break;
            }
            eventData.Use();
        }

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            Focused?.Invoke(this);
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            // Focus taken away mid-rename (a click elsewhere) keeps the name as it was.
            EndEdit(false);
            base.OnDeselect(eventData);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (!IsActive() || !IsInteractable())
                return;
            if (IsEditing)
                EndEdit(true);
            else
                BeginEdit();
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (!IsActive())
                return;
            if (IsEditing)
                EndEdit(false);
            else
                Cancelled?.Invoke(this);
        }

        protected override void Awake()
        {
            base.Awake();
            // Colours are driven per state here; Selectable's own tint would multiply on top.
            transition = Transition.None;
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            m_Focused = state is SelectionState.Selected or SelectionState.Highlighted or SelectionState.Pressed;
            Apply();
        }

        // Up rolls forward through the letters, then a space, then wraps.
        private void Roll(int direction)
        {
            string letters = Letters();
            int count = letters.Length + 1; // the extra slot is the space
            char current = m_Buffer[m_Cursor];
            int index = current == ' ' ? letters.Length : letters.IndexOf(current);
            if (index < 0)
                index = letters.Length;
            index = ((index + direction) % count + count) % count;
            m_Buffer[m_Cursor] = index == letters.Length ? ' ' : letters[index];
            Apply();
        }

        // Moving right off the end grows the name by a space, up to the max; spaces left at the end are trimmed on keep.
        private void MoveCursor(int direction)
        {
            int next = Mathf.Clamp(m_Cursor + direction, 0, maxLength - 1);
            if (next == m_Cursor)
                return;
            if (next >= m_Buffer.Length)
                m_Buffer.Append(' ');
            m_Cursor = next;
            Apply();
        }

        private string Letters() => validCharacters != null && validCharacters.Count > 0
            ? validCharacters.Characters
            : "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

        private char FirstLetter() => Letters()[0];

        private bool IsAllowed(char c) => c == ' ' || Letters().IndexOf(c) >= 0;

        private void Apply()
        {
            bool focused = m_Focused && IsInteractable();
            Color plateColor = IsEditing ? editingPlate : focused ? focusedPlate : idlePlate;
            Color text = IsEditing ? editingText : focused ? focusedText : idleName;
            if (plate != null)
                plate.color = plateColor;
            if (accent != null)
                accent.color = focused && !IsEditing ? focusedText : m_Accent;
            if (tagLabel != null)
                tagLabel.color = focused && !IsEditing ? focusedText : m_Accent;
            if (nameLabel == null)
                return;
            nameLabel.color = text;
            nameLabel.text = IsEditing ? EditingText() : m_Name.ToUpperForLocale();
        }

        // The rolled letter in the highlight colour and underlined; a selected space shows as an underscore.
        private string EditingText()
        {
            string selected = ColorUtility.ToHtmlStringRGB(editingSelected);
            m_Display.Clear();
            for (int i = 0; i < m_Buffer.Length; i++) {
                char c = m_Buffer[i];
                if (i == m_Cursor)
                    m_Display.Append("<color=#").Append(selected).Append("><u>").Append(c == ' ' ? '_' : c).Append("</u></color>");
                else
                    m_Display.Append(c);
            }
            return m_Display.ToString();
        }
    }
}
