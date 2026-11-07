using CQC.Game.UI.InputGlyphs;
using System.Collections.Generic;
using CQC.Game.Localization;
using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine.InputSystem.UI;
using CQC.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>
    /// The rebind screen for one control scheme (keyboard or gamepad), shown in place of the settings rows. One row per
    /// ship binding; submit listens for a new control (Esc / Start cancels). Edits a private copy of the actions and
    /// stores its overrides as JSON in the edited <see cref="PlayerControlSettings"/> field, so they save with the
    /// controls and the ship applies them through <see cref="ControlPads.ApplyBindings"/>.
    /// </summary>
    internal sealed class RebindPage
    {
        private const string ShipMap = "Player";

        private readonly SettingsPanel m_Panel;
        private readonly MainMenuJuice m_Juice;
        private readonly RectTransform m_Host;
        private readonly List<SettingRow> m_Rows = new();

        private RectTransform m_Root;
        private InputActionAsset m_Copy;
        private string m_Scheme;
        private SettingEntry m_Field;
        private ISettingTarget m_Target;
        private InputActionRebindingExtensions.RebindingOperation m_Operation;
        private BindingRow m_Listening;

        // The rebind dialog: "Press a key to bind to Fire", the control in a box, then [A] Accept / [B] Cancel.
        private RectTransform m_Dialog;
        private TMP_Text m_DialogHeading;
        private TMP_Text m_DialogControl;
        private TMP_Text m_DialogListenHint;
        private RectTransform m_DialogChoices;
        private bool m_Captured;
        private float m_AcceptAfter;
        private string m_PreviousOverride;
        private GameObject m_LastFocus;
        private float m_InputBackAt;

        public bool IsOpen { get; private set; }

        /// <summary>True while waiting for the player to press the new control (and briefly after).</summary>
        public bool Listening => m_Listening != null || Time.unscaledTime < m_InputBackAt;

        public RebindPage(SettingsPanel panel, MainMenuJuice juice, RectTransform host)
        {
            m_Panel = panel;
            m_Juice = juice;
            m_Host = host;
        }

        /// <summary>Shows the bindings of <paramref name="scheme"/> from <paramref name="template"/>'s ship map.</summary>
        public bool Open(InputActionAsset template, string scheme, SettingEntry field, ISettingTarget target)
        {
            var map = template != null ? template.FindActionMap(ShipMap) : null;
            if (map == null) {
                Debug.LogWarning($"Rebind: no '{ShipMap}' action map on the UI actions asset.");
                return false;
            }
            Close();
            m_Scheme = scheme;
            m_Field = field;
            m_Target = target;
            m_Copy = Object.Instantiate(template);
            m_Copy.Disable();
            string json = (string)field.GetValue(target.Read());
            if (!string.IsNullOrEmpty(json))
                m_Copy.LoadBindingOverridesFromJson(json);

            m_Root = MainMenuController.CreateRect("Rebind " + scheme, m_Host, new Vector2(0f, 1f));
            m_Root.sizeDelta = m_Juice.settingsRowSize;
            // One row per control (an action, or one direction of a composite). A second binding for the same
            // control is its Alt, shown in a second column rather than as another row.
            BuildColumnHeader();
            int index = 1;
            foreach (var action in m_Copy.FindActionMap(ShipMap).actions) {
                var groups = new List<(string label, List<int> indices)>();
                for (int i = 0; i < action.bindings.Count; i++) {
                    var binding = action.bindings[i];
                    if (binding.isComposite || !ControlPads.InScheme(binding, scheme))
                        continue;
                    string label = binding.isPartOfComposite
                        ? $"Settings.Bind.{action.name}.{binding.name}"
                        : $"Settings.Bind.{action.name}";
                    int g = groups.FindIndex(x => x.label == label);
                    if (g < 0)
                        groups.Add((label, new List<int> { i }));
                    else if (groups[g].indices.Count < 2)
                        groups[g].indices.Add(i);
                }
                foreach (var (label, indices) in groups) {
                    var row = (BindingRow)m_Panel.AddRow(m_Root, index++, label, null, target,
                        go => {
                            var r = go.AddComponent<BindingRow>();
                            r.Setup(this, action, indices.ToArray());
                            return r;
                        }, label);
                    row.Focused += r => m_LastFocus = r.gameObject;
                    m_Rows.Add(row);
                }
            }
            SettingsPanel.Relink(m_Rows);
            IsOpen = true;
            m_Panel.StaggerIn(m_Rows);
            SettingsPanel.Select(FirstRow());
            return true;
        }

        public void Close()
        {
            Cancel();
            IsOpen = false;
            m_Rows.Clear();
            if (m_Root != null)
                Object.Destroy(m_Root.gameObject);
            if (m_Copy != null)
                Object.Destroy(m_Copy);
            m_Root = null;
            m_Copy = null;
        }

        public void Dispose() => Close();

        public void Tick()
        {
            var es = EventSystem.current;
            if (es != null)
                es.sendNavigationEvents = !Listening;
            if (!m_Captured || Time.unscaledTime < m_AcceptAfter || es == null)
                return;
            // Accept / Cancel come from the menu's own Submit and Cancel, so they follow the player's device.
            var module = es.GetComponent<InputSystemUIInputModule>();
            if (module == null)
                return;
            if (module.submit != null && module.submit.action.WasPressedThisFrame())
                Accept();
            else if (module.cancel != null && module.cancel.action.WasPressedThisFrame())
                Reject();
        }

        public GameObject FirstRow() => m_Rows.Count > 0 ? m_Rows[0].gameObject : null;

        /// <summary>Redraws every binding (e.g. after the driving pad changes, so glyphs match it).</summary>
        public void RefreshRows()
        {
            foreach (var row in m_Rows)
                row.Refresh();
        }

        public void SelectLast() => SettingsPanel.Select(m_LastFocus != null ? m_LastFocus : FirstRow());

        /// <summary>Puts the highlighted binding back to its default.</summary>
        public void ResetSelected()
        {
            var es = EventSystem.current;
            var row = es != null && es.currentSelectedGameObject != null ? es.currentSelectedGameObject.GetComponent<BindingRow>() : null;
            if (row == null || Listening)
                return;
            row.Action.RemoveBindingOverride(row.BindingIndex);
            Store();
        }

        /// <summary>Puts every binding of this scheme back to its default.</summary>
        public void ResetAll()
        {
            if (m_Copy == null)
                return;
            m_Copy.RemoveAllBindingOverrides();
            Store();
        }

        internal void StartRebind(BindingRow row)
        {
            if (Listening || m_Copy == null)
                return;
            m_Listening = row;
            m_Captured = false;
            m_PreviousOverride = row.Action.bindings[row.BindingIndex].overridePath;
            row.Refresh();
            ShowDialog(row);
            var op = row.Action.PerformInteractiveRebinding(row.BindingIndex)
                .WithControlsExcluding("<Pointer>/position")
                .WithControlsExcluding("<Pointer>/delta")
                .WithCancelingThrough("<Keyboard>/escape")
                .WithCancelingThrough("<Gamepad>/start")
                .OnMatchWaitForAnother(0.1f)
                .OnComplete(_ => Captured())
                .OnCancel(_ => Finish(false));
            if (m_Scheme == ControlPads.GamepadScheme)
                op.WithControlsHavingToMatchPath("<Gamepad>");
            else
                op.WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>");
            m_Operation = op;
            op.Start();
        }

        // A control was pressed: show it and wait for Accept or Cancel. The settle time stops the bound press (often
        // the Submit button itself) from accepting straight away.
        private void Captured()
        {
            m_Operation?.Dispose();
            m_Operation = null;
            m_Captured = true;
            m_AcceptAfter = Time.unscaledTime + m_Juice.settingsRebindSettle;
            ShowControl(m_Listening, captured: true);
        }

        private void Accept() => Finish(true);

        // Cancel after a capture puts the binding back as it was.
        private void Reject()
        {
            var row = m_Listening;
            if (row != null) {
                if (string.IsNullOrEmpty(m_PreviousOverride))
                    row.Action.RemoveBindingOverride(row.BindingIndex);
                else
                    row.Action.ApplyBindingOverride(row.BindingIndex, m_PreviousOverride);
            }
            Finish(false);
        }

        private void Finish(bool stored)
        {
            var row = m_Listening;
            m_Listening = null;
            m_Captured = false;
            HideDialog();
            m_Operation?.Dispose();
            m_Operation = null;
            m_InputBackAt = Time.unscaledTime + m_Juice.settingsRebindSettle;
            if (stored)
                Store();
            row?.Refresh();
            if (row != null)
                SettingsPanel.Select(row.gameObject);
        }

        private void Cancel()
        {
            if (m_Captured)
                Reject();
            HideDialog();
            if (m_Operation == null)
                return;
            m_Operation.Cancel();
            m_Operation?.Dispose();
            m_Operation = null;
            m_Listening = null;
        }

        // Writes this scheme's overrides into the edited controls and applies them.
        private void Store()
        {
            m_Field.SetValue(m_Target.Write(), m_Copy.SaveBindingOverridesAsJson());
            m_Target.Apply();
            foreach (var row in m_Rows)
                row.Refresh();
        }

        public bool IsListening(BindingRow row) => m_Listening == row && !m_Captured;

        // CONTROL / ALT over the two value columns, in the first row slot.
        private void BuildColumnHeader()
        {
            var j = m_Juice;
            float valueLeft = j.settingsRowSize.x - j.buttonTextInset * 0.5f - j.settingsValueWidth;
            float half = j.settingsValueWidth * 0.5f;
            Header("Settings.Bind.Control", valueLeft);
            Header("Settings.Bind.Alt", valueLeft + half);

            void Header(string key, float x)
            {
                var text = MainMenuController.CreateText(key, m_Root, j.headingFont, j.settingsLabelSize * 0.8f, Superficial35Palette.TextMuted);
                var rect = text.rectTransform;
                MainMenuController.SetAnchors(rect, new Vector2(0f, 1f));
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = new Vector2(half, j.settingsRowSize.y);
                rect.anchoredPosition = new Vector2(x, -j.settingsRowSize.y * 0.5f);
                text.alignment = TextAlignmentOptions.Midline;
                text.text = TextTables.Ui(key).ToUpperForLocale();
                text.raycastTarget = false;
            }
        }

        // ---------------------------------------------------------------- Dialog

        private void ShowDialog(BindingRow row)
        {
            if (m_Dialog == null)
                BuildDialog();
            string action = row.LabelText;
            bool keyboard = m_Scheme != ControlPads.GamepadScheme;
            m_DialogHeading.text = TextTables.Ui(keyboard ? "Settings.Bind.PressKey" : "Settings.Bind.PressButton", action).ToUpperForLocale();
            m_DialogListenHint.text = TextTables.Ui(keyboard ? "Settings.Bind.ListenHintKeyboard" : "Settings.Bind.ListenHintPad");
            ShowControl(row, captured: false);
            m_Dialog.gameObject.SetActive(true);
            m_Dialog.SetAsLastSibling();
        }

        // Before a press the box shows the current control dimmed; after, the new one in full.
        private void ShowControl(BindingRow row, bool captured)
        {
            if (m_Dialog == null || row == null)
                return;
            // "?" until something is pressed; then the new control.
            m_DialogControl.text = !captured ? "?" : GlyphFor(row.Action, row.BindingIndex) ??
                                   row.Action.GetBindingDisplayString(row.BindingIndex).ToUpperInvariant();
            m_DialogControl.color = captured ? Superficial35Palette.White : Superficial35Palette.TextMuted;
            m_DialogListenHint.gameObject.SetActive(!captured);
            m_DialogChoices.gameObject.SetActive(captured);
        }

        private void HideDialog()
        {
            if (m_Dialog != null)
                m_Dialog.gameObject.SetActive(false);
        }

        private void BuildDialog()
        {
            var j = m_Juice;
            // On the canvas itself, so the dim covers the whole screen and the dialog is centred on it.
            var canvas = m_Panel.Root.GetComponentInParent<Canvas>().rootCanvas.transform;
            m_Dialog = MainMenuController.CreateRect("Rebind Dialog", canvas, Vector2.zero, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(m_Dialog);
            MainMenuController.AddPlate(m_Dialog, Superficial35Palette.Black, j.creditsDimAlpha, null).raycastTarget = true;
            var centre = new Vector2(0.5f, 0.5f);

            // Heading on the Cyan plate, like the other settings prompts.
            var plate = MainMenuController.CreateRect("Heading Plate", m_Dialog, centre);
            plate.sizeDelta = new Vector2(1100f, 80f);
            plate.anchoredPosition = new Vector2(0f, 150f);
            MainMenuController.AddPlate(plate, Superficial35Palette.Primary, 1f, j.plateSprite);
            m_DialogHeading = MainMenuController.CreateText("Heading", plate, j.headingFont, 48f, Superficial35Palette.Black);
            MainMenuController.Stretch(m_DialogHeading.rectTransform, 24f);
            m_DialogHeading.alignment = TextAlignmentOptions.Center;

            // The control, big, in an Ink box.
            var box = MainMenuController.CreateRect("Control Box", m_Dialog, centre);
            box.sizeDelta = new Vector2(420f, 150f);
            box.anchoredPosition = new Vector2(0f, 0f);
            MainMenuController.AddPlate(box, Superficial35Palette.Ink, 1f, j.plateSprite);
            m_DialogControl = MainMenuController.CreateText("Control", box, j.headingFont, 64f, Superficial35Palette.White);
            MainMenuController.Stretch(m_DialogControl.rectTransform, 12f);
            m_DialogControl.alignment = TextAlignmentOptions.Center;
            var catalog = Catalog;
            if (catalog != null && catalog.Entries.Count > 0)
                m_DialogControl.spriteAsset = catalog.Entries[0].TmpSpriteAsset;

            // While listening: how to back out (A / B would be bound, so they can't be the way out yet).
            m_DialogListenHint = MainMenuController.CreateText("Listen Hint", m_Dialog, j.headingFont, 32f, Superficial35Palette.TextMuted);
            var hint = m_DialogListenHint.rectTransform;
            MainMenuController.SetAnchors(hint, centre);
            hint.sizeDelta = new Vector2(1100f, 48f);
            hint.anchoredPosition = new Vector2(0f, -130f);
            m_DialogListenHint.alignment = TextAlignmentOptions.Center;

            // After a press: [A] Accept   [B] Cancel, clickable.
            m_DialogChoices = MainMenuController.CreateRect("Choices", m_Dialog, centre);
            m_DialogChoices.anchoredPosition = new Vector2(0f, -130f);
            var accept = m_Panel.CreateHint(m_DialogChoices, "Settings.Bind.Accept", () => { if (m_Captured) Accept(); });
            var cancel = m_Panel.CreateHint(m_DialogChoices, "Settings.Bind.Cancel", () => { if (m_Captured) Reject(); });
            if (accept != null && cancel != null) {
                float gap = j.settingsHintSpacing;
                float total = accept.sizeDelta.x + gap + cancel.sizeDelta.x;
                foreach (var r in new[] { accept, cancel }) {
                    r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                    r.pivot = new Vector2(0f, 0.5f);
                }
                accept.anchoredPosition = new Vector2(-total * 0.5f, 0f);
                cancel.anchoredPosition = new Vector2(-total * 0.5f + accept.sizeDelta.x + gap, 0f);
            }
            m_Dialog.gameObject.SetActive(false);
        }

        public InputGlyphCatalog Catalog => m_Panel.GlyphCatalog;

        /// <summary>The binding's control as a glyph sprite tag in the pad's style, or null if the catalog has none.</summary>
        public string GlyphFor(InputAction action, int bindingIndex)
        {
            var catalog = Catalog;
            if (catalog == null)
                return null;
            string path = action.bindings[bindingIndex].effectivePath;
            InputGlyphSet set;
            if (m_Scheme != ControlPads.GamepadScheme)
                set = InputGlyphSet.KeyboardMouse;
            else if (ButtonPromptStyle.GamepadOverride != InputGlyphSet.None)
                set = ButtonPromptStyle.GamepadOverride;
            else {
                var pad = m_Panel.LastDevice as Gamepad ?? Gamepad.current;
                set = pad != null ? PlayerInputGlyphResolver.GetGlyphSet(pad) : InputGlyphSet.Xbox;
            }
            return catalog.TryGetSpriteTag(set, path, out var tag) ? $"<size=140%>{tag}</size>" : null;
        }
    }

    /// <summary>One binding on the rebind screen: the action on the left, its control on the right.</summary>
    [AddComponentMenu("")]
    internal sealed class BindingRow : SettingRow
    {
        private RebindPage m_Page;
        private int[] m_Indices;
        private int m_Column;
        private TMP_Text m_Alt;
        private RectTransform m_Underline;
        private bool m_Focused;

        public InputAction Action { get; private set; }

        /// <summary>The binding in the picked column (Control or Alt).</summary>
        public int BindingIndex => m_Indices[Mathf.Min(m_Column, m_Indices.Length - 1)];

        public void Setup(RebindPage page, InputAction action, int[] indices)
        {
            m_Page = page;
            Action = action;
            m_Indices = indices;
        }

        // Two cells: Control (left half) and Alt (right half). Left / right picks the cell; the picked one is
        // underlined while the row has focus, and Submit rebinds it.
        protected override void BuildValue()
        {
            HideArrows();
            var catalog = m_Page.Catalog;
            var sprites = catalog != null && catalog.Entries.Count > 0 ? catalog.Entries[0].TmpSpriteAsset : null;
            var main = ValueText.rectTransform;
            main.anchorMin = new Vector2(0f, 0f);
            main.anchorMax = new Vector2(0.5f, 1f);
            main.offsetMin = main.offsetMax = Vector2.zero;
            ValueText.alignment = TextAlignmentOptions.Midline;
            ValueText.spriteAsset = sprites;

            m_Alt = MainMenuController.CreateText("Alt", ValueArea, Juice.headingFont, Juice.settingsValueSize, Juice.idle.foreground);
            var alt = m_Alt.rectTransform;
            alt.anchorMin = new Vector2(0.5f, 0f);
            alt.anchorMax = new Vector2(1f, 1f);
            alt.offsetMin = alt.offsetMax = Vector2.zero;
            m_Alt.alignment = TextAlignmentOptions.Midline;
            m_Alt.spriteAsset = sprites;
            m_Alt.raycastTarget = false;

            // The picked cell gets a dark box behind it while the row has focus, so it's clear which binding
            // Submit will change.
            m_Underline = MainMenuController.CreateRect("Cell Box", ValueArea, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f));
            m_Underline.sizeDelta = new Vector2(ValueArea.sizeDelta.x * 0.46f, ValueArea.sizeDelta.y - 10f);
            m_Underline.SetAsFirstSibling();
            var box = MainMenuController.AddPlate(m_Underline, Superficial35Palette.Black, 0.35f, null);
            box.raycastTarget = false;
        }

        protected override bool Step(int direction)
        {
            int next = Mathf.Clamp(m_Column + direction, 0, m_Indices.Length - 1);
            if (next != m_Column) {
                m_Column = next;
                Refresh();
            }
            return false;
        }

        protected override void Submit() => m_Page.StartRebind(this);

        protected override string Describe() => Cell(0);

        protected override void RefreshValue()
        {
            if (m_Alt == null)
                return;
            m_Alt.text = m_Indices.Length > 1 ? Cell(1) : "-";
            m_Alt.color = m_Focused ? Juice.focused.foreground : Juice.idle.foreground;
            PlaceUnderline();
        }

        protected override void ApplyAccent(bool focused)
        {
            m_Focused = focused;
            RefreshValue();
        }

        private void PlaceUnderline()
        {
            m_Underline.gameObject.SetActive(m_Focused);
            float x = ValueArea.sizeDelta.x * (m_Column == 0 ? 0.25f : 0.75f);
            m_Underline.anchoredPosition = new Vector2(x, 0f);
        }

        private string Cell(int column)
        {
            if (column >= m_Indices.Length)
                return "-";
            if (column == m_Column && m_Page.IsListening(this))
                return TextTables.Ui("Settings.Bind.Listening").ToUpperForLocale();
            int index = m_Indices[column];
            return m_Page.GlyphFor(Action, index) ?? Action.GetBindingDisplayString(index).ToUpperInvariant();
        }
    }
}
