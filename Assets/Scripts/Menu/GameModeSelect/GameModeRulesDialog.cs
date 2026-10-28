using System.Collections.Generic;
using System.Globalization;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Loading;
using CQC.Game.Localization;
using CQC.Game.Menu.Transitions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace CQC.Game.Menu.GameModeSelect
{
    /// <summary>
    /// Rules dialog on Game Mode Select. UI/EditRules (Y / R) on a highlighted, playable mode opens a row per
    /// <see cref="RuleSetting"/> its implementation exposes; Left/Right steps a value. Submit saves and closes; Cancel or
    /// EditRules closes without saving. Settings are found on the mode's implementation, so new rules need no changes here. Values are read
    /// and stepped on a throwaway copy of the implementation and stored in <see cref="GameStartupInfo.RuleOverrides"/>,
    /// which the loaded match applies.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Game Mode Rules Dialog")]
    public sealed class GameModeRulesDialog : MonoBehaviour
    {
        [SerializeField, Tooltip("Finds the implementation, and so the rules, of the highlighted mode.")]
        private GameModeImplementationRegistry registry;
        [SerializeField, Tooltip("UI/EditRules: opens the dialog for the highlighted mode, and closes it.")]
        private InputActionReference editRulesAction;
        [SerializeField, Tooltip("UI/ResetRules: puts every setting in the open dialog back to the mode's defaults.")]
        private InputActionReference resetAction;

        [Header("Dialog")]
        [SerializeField, Tooltip("Shown while open; covers the screen so the mode list behind can't be hovered.")]
        private GameObject dialog;
        [SerializeField] private TMP_Text title;
        [SerializeField, Tooltip("{0} is the mode name. Edit the text in the UI string table.")]
        private LocalizedString titleFormatText = new();
        [SerializeField, Tooltip("Row per setting; the themed game mode button.")]
        private GameModeSelectButton rowPrefab;
        [SerializeField] private RectTransform rowParent;
        [SerializeField, Tooltip("Shown for a setting with no limit. Edit the text in the UI string table.")]
        private LocalizedString unlimitedText = new();
        [SerializeField, Tooltip("Alpha of an arrow that can't step any further.")] private string dimArrowAlpha = "#40";

        [Header("Hints")]
        [SerializeField, Tooltip("EditRules hint on the main screen; hidden while the highlighted mode has no rules to change.")]
        private GameObject openHint;

        [Header("Lock")]
        [SerializeField, Tooltip("Stop taking pointer input while the dialog is open (the mode list), so hovering can't highlight them.")]
        private CanvasGroup[] lockedWhileOpen = System.Array.Empty<CanvasGroup>();

        private readonly List<RuleSetting> m_Settings = new();
        private readonly List<GameModeSelectButton> m_Rows = new();
        private readonly List<Selectable> m_ActiveRows = new();
        private readonly Dictionary<GameModeSelectButton, TMP_Text> m_Values = new();
        private readonly Dictionary<GameModeDescription, bool> m_HasSettings = new();
        // Edits land here and only reach GameStartupInfo on Submit, so Cancel discards them.
        private readonly MatchRuleOverrides m_Pending = new();
        private AbstractGameModeImplementation m_Preview;
        private GameModeSelectButton m_ModeButton;
        private Selectable m_DialogFocus;
        private GameObject m_LastSelected;

        private static bool Busy => SceneTransitioner.IsTransitioning;
        public bool IsOpen => m_Preview != null;

        private void Awake()
        {
            if (dialog != null)
                dialog.SetActive(false);
            if (openHint != null)
                openHint.SetActive(false);
        }

        private void OnEnable()
        {
            if (editRulesAction != null && editRulesAction.action != null) {
                editRulesAction.action.performed += OnEditRules;
                editRulesAction.action.Enable();
            }
            if (resetAction != null && resetAction.action != null) {
                resetAction.action.performed += OnReset;
                resetAction.action.Enable();
            }
        }

        private void OnDisable()
        {
            if (editRulesAction != null && editRulesAction.action != null)
                editRulesAction.action.performed -= OnEditRules;
            if (resetAction != null && resetAction.action != null)
                resetAction.action.performed -= OnReset;
            Close(false, false);
        }

        // The hint follows the highlighted mode; checked only when the selection changes.
        private void Update()
        {
            if (IsOpen) {
                KeepFocusInDialog();
                return;
            }
            var es = EventSystem.current;
            var selected = es != null ? es.currentSelectedGameObject : null;
            if (selected == m_LastSelected)
                return;
            m_LastSelected = selected;
            if (openHint != null)
                openHint.SetActive(CanOpen(FocusedModeButton()));
        }

        // Input stays in the dialog until it closes: a selection that lands anywhere else (a click on empty space, a stray
        // navigation event) goes straight back to the last focused row.
        private void KeepFocusInDialog()
        {
            var es = EventSystem.current;
            if (es == null)
                return;
            var selected = es.currentSelectedGameObject;
            if (selected != null && selected.TryGetComponent(out Selectable row) && m_ActiveRows.Contains(row)) {
                m_DialogFocus = row;
                return;
            }
            Select(m_DialogFocus != null ? m_DialogFocus : m_ActiveRows.Count > 0 ? m_ActiveRows[0] : null);
        }

        private void SetMenuLocked(bool locked)
        {
            foreach (var group in lockedWhileOpen) {
                if (group != null)
                    group.blocksRaycasts = !locked;
            }
        }

        private void OnEditRules(InputAction.CallbackContext _) => ToggleRules();

        /// <summary>Opens the dialog for the highlighted mode, or closes it without saving; UI/EditRules or its hint.</summary>
        public void ToggleRules()
        {
            if (Busy)
                return;
            if (IsOpen)
                Close(true, false);
            else
                Open(FocusedModeButton());
        }

        private void OnReset(InputAction.CallbackContext _) => ResetRules();

        /// <summary>Puts the open dialog's settings back to the defaults; UI/ResetRules or its hint.</summary>
        public void ResetRules()
        {
            if (!Busy && IsOpen)
                ResetToDefaults();
        }

        // Drops this mode's pending values and reads the defaults from a fresh copy of the asset. Like any edit, it is
        // only kept on Submit.
        private void ResetToDefaults()
        {
            foreach (var setting in m_Settings)
                m_Pending.Remove(setting.Id);
            Destroy(m_Preview);
            m_Preview = registry.GetImplementation(m_ModeButton.GameMode).CreateSettingsPreview();
            m_Preview.GetRuleSettings(m_Settings);
            RefreshAll();
        }

        private static GameModeSelectButton FocusedModeButton()
        {
            var es = EventSystem.current;
            var selected = es != null ? es.currentSelectedGameObject : null;
            return selected != null && selected.TryGetComponent(out GameModeSelectButton button) ? button : null;
        }

        private bool CanOpen(GameModeSelectButton button)
        {
            if (button == null || button.GameMode == null || button.Locked)
                return false;
            var mode = button.GameMode;
            if (!m_HasSettings.TryGetValue(mode, out bool has)) {
                var implementation = registry != null ? registry.GetImplementation(mode) : null;
                if (implementation != null) {
                    var preview = implementation.CreateSettingsPreview();
                    preview.GetRuleSettings(m_Settings);
                    has = m_Settings.Count > 0;
                    m_Settings.Clear();
                    Destroy(preview);
                }
                m_HasSettings[mode] = has;
            }
            return has;
        }

        private void Open(GameModeSelectButton button)
        {
            if (!CanOpen(button))
                return;

            m_ModeButton = button;
            m_Preview = registry.GetImplementation(button.GameMode).CreateSettingsPreview();
            m_Preview.GetRuleSettings(m_Settings);
            m_Pending.CopyFrom(GameStartupInfo.RuleOverrides);
            foreach (var setting in m_Settings)
                m_Pending.ApplyTo(setting);

            if (title != null)
                title.text = titleFormatText.Resolve(button.GameMode.Name);
            if (openHint != null)
                openHint.SetActive(false);
            dialog.SetActive(true);
            SetMenuLocked(true);

            m_ActiveRows.Clear();
            for (int i = 0; i < m_Settings.Count; i++) {
                var row = Row(i);
                row.gameObject.SetActive(true);
                m_ActiveRows.Add(row);
                Refresh(i);
            }
            for (int i = m_Settings.Count; i < m_Rows.Count; i++)
                m_Rows[i].gameObject.SetActive(false);
            LinkVertically(m_ActiveRows);

            if (rowParent != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(rowParent);
            Select(m_ActiveRows.Count > 0 ? m_ActiveRows[0] : null);
        }

        private void Close(bool restoreFocus, bool save)
        {
            if (!IsOpen)
                return;

            if (save)
                GameStartupInfo.RuleOverrides.CopyFrom(m_Pending);
            m_Pending.Clear();
            Destroy(m_Preview);
            m_Preview = null;
            m_Settings.Clear();
            if (dialog != null)
                dialog.SetActive(false);
            if (restoreFocus && m_ModeButton != null)
                Select(m_ModeButton);
            m_ModeButton = null;
            m_LastSelected = null;
            m_DialogFocus = null;
            SetMenuLocked(false);
        }

        private GameModeSelectButton Row(int index)
        {
            while (m_Rows.Count <= index)
                m_Rows.Add(CreateRow(m_Rows.Count));
            return m_Rows[index];
        }

        private GameModeSelectButton CreateRow(int index)
        {
            var row = Instantiate(rowPrefab, rowParent);
            row.name = $"Rule {index + 1}";
            row.Locked = false;
            // Rule rows never show a game mode icon; drop its slot so long labels get the room.
            var icon = row.transform.Find("Icon");
            if (icon != null)
                icon.gameObject.SetActive(false);
            // Label left, value (with its arrows) right: a copy of the label beside it in the row's layout.
            var label = row.GetComponentInChildren<TMP_Text>(true);
            if (label != null) {
                var value = Instantiate(label, label.transform.parent);
                value.name = "Value";
                value.transform.SetSiblingIndex(label.transform.GetSiblingIndex() + 1);
                value.alignment = TextAlignmentOptions.Right;
                if (value.TryGetComponent(out LayoutElement valueLayout))
                    valueLayout.flexibleWidth = 0;
                value.gameObject.AddComponent<RuleRowValueTint>().Init(label);
                label.alignment = TextAlignmentOptions.Left;
                m_Values[row] = value;
            }
            row.Submitted += _ => {
                if (!Busy)
                    Close(true, true);
            };
            row.Cancelled += _ => {
                if (!Busy)
                    Close(true, false);
            };
            // Left/Right come through UI navigation (stick, D-pad, arrows, A/D). The D-pad and arrows also drive
            // UI/Previous and UI/Next, so only navigation steps values: listening to both would step twice.
            System.Action<int> step = direction => {
                if (!Busy)
                    Step(index, direction);
            };
            row.gameObject.AddComponent<RuleRowStepper>().Stepped += step;
            // The mouse steps by clicking either side of the value's arrows.
            if (m_Values.TryGetValue(row, out var valueText))
                valueText.gameObject.AddComponent<ValueClickStepper>().Stepped += step;
            return row;
        }

        private void Step(int index, int direction)
        {
            if (!IsOpen || index >= m_Settings.Count)
                return;
            var setting = m_Settings[index];
            if (!setting.StepBy(direction))
                return;
            m_Pending.Set(setting.Id, setting.Value);
            // Linked settings (e.g. time and kill limits) change which way each other can step.
            RefreshAll();
        }

        private void RefreshAll()
        {
            for (int i = 0; i < m_Settings.Count; i++)
                Refresh(i);
        }

        private void Refresh(int index)
        {
            var setting = m_Settings[index];
            var row = m_Rows[index];
            row.SetContent(setting.Label.Resolve(), null);
            if (m_Values.TryGetValue(row, out var value))
                value.text = Stepper(FormatValue(setting), setting.CanDecrease, setting.CanIncrease);
        }

        private string FormatValue(RuleSetting setting)
        {
            if (setting.IsUnlimited)
                return unlimitedText.Resolve();
            float value = setting.Value;
            if (setting.ZeroLabel != null && Mathf.Approximately(value, 0f))
                return setting.ZeroLabel.Resolve();
            switch (setting.Kind) {
                case RuleSettingKind.Integer:
                    return Mathf.RoundToInt(value).ToString(CultureInfo.CurrentCulture);
                case RuleSettingKind.Decimal:
                    return value.ToString("0.##", CultureInfo.CurrentCulture);
                case RuleSettingKind.Time:
                    int seconds = Mathf.Max(0, Mathf.RoundToInt(value));
                    return $"{seconds / 60:00}:{seconds % 60:00}";
                case RuleSettingKind.Choice:
                    int choice = Mathf.RoundToInt(value);
                    return choice >= 0 && choice < setting.Choices.Count && setting.Choices[choice] != null
                        ? setting.Choices[choice].Resolve()
                        : string.Empty;
                default:
                    return string.Empty;
            }
        }

        // "< 05:00 >" with an arrow dimmed once it can't step any further.
        private string Stepper(string value, bool canDecrease, bool canIncrease)
            => $"{Arrow("<", canDecrease)} {value} {Arrow(">", canIncrease)}";

        private string Arrow(string arrow, bool enabled)
            => enabled ? $"<noparse>{arrow}</noparse>" : $"<alpha={dimArrowAlpha}><noparse>{arrow}</noparse><alpha=#FF>";

        private static void LinkVertically(List<Selectable> rows)
        {
            for (int i = 0; i < rows.Count; i++) {
                rows[i].navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? rows[i - 1] : null,
                    selectOnDown = i < rows.Count - 1 ? rows[i + 1] : null
                };
            }
        }

        private static void Select(Selectable target)
        {
            var es = EventSystem.current;
            if (es != null && target != null && target.gameObject.activeInHierarchy)
                es.SetSelectedGameObject(target.gameObject);
        }
    }
}
