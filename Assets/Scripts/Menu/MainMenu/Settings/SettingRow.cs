using System.Collections.Generic;
using System;
using CQC.Game.Localization;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
using CQC.Settings;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>
    /// One settings-menu row: label on the left, "◀ value ▶" on the right. Left/right (stick, D-pad, arrows, clicks on the
    /// arrows) steps the value; submit or a click on the row steps it forward. Subclasses decide what a step means and
    /// how the value reads. Register new kinds in <see cref="SettingRowFactory"/>.
    /// </summary>
    [AddComponentMenu("")]
    public abstract class SettingRow : Selectable, ISubmitHandler, IPointerClickHandler
    {
        protected MainMenuJuice Juice { get; private set; }
        protected SettingEntry Entry { get; private set; }
        protected ISettingTarget Source { get; private set; }
        protected RectTransform ValueArea { get; private set; }
        protected TMP_Text ValueText => m_Value;

        private Image m_Plate;
        private TMP_Text m_Label;
        private string m_BaseLabel;
        private TMP_Text m_Value;
        private TMP_Text m_Left;
        private TMP_Text m_Right;
        private bool m_Focused;
        private Tween m_ScaleTween;

        /// <summary>Raised after the player changes the value.</summary>
        public event Action<SettingRow> ValueChanged;

        /// <summary>Raised when the row gains focus.</summary>
        public event Action<SettingRow> Focused;

        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Raised when the player activates an <see cref="SettingKind.Action"/> row.</summary>
        public event Action<SettingRow> Activated;

        public SettingEntry Setting => Entry;

        /// <summary>The row's label as shown (upper case, without any change marker).</summary>
        public string LabelText => m_BaseLabel;
        public ISettingTarget Target => Source;

        /// <summary>The settings object to read the value from.</summary>
        protected object ReadTarget => Source.Read();

        /// <summary>The settings object to write to (may create a pad's own controls on first edit).</summary>
        protected object WriteTarget => Source.Write();

        protected void RaiseActivated() => Activated?.Invoke(this);

        /// <param name="entry">The setting, or null for a menu-only row (then <paramref name="labelKey"/> names it).</param>
        internal void Build(MainMenuJuice juice, SettingEntry entry, ISettingTarget source, Vector2 size, string labelKey = null)
        {
            Juice = juice;
            Entry = entry;
            Source = source;
            Rect.sizeDelta = size;
            transition = Transition.None;

            m_Plate = MainMenuController.AddPlate(Rect, juice.idle.background, juice.idlePlateAlpha, juice.plateSprite);
            m_Plate.raycastTarget = true;
            targetGraphic = m_Plate;

            m_Label = MainMenuController.CreateText("Label", Rect, juice.headingFont, juice.settingsLabelSize, juice.idle.foreground);
            MainMenuController.Stretch(m_Label.rectTransform, juice.buttonTextInset);
            m_Label.rectTransform.offsetMax = new Vector2(-(juice.settingsValueWidth + juice.buttonTextInset), 0f);
            m_Label.alignment = TextAlignmentOptions.MidlineLeft;
            m_Label.text = TextTables.Ui(labelKey ?? entry.LabelKey).ToUpperForLocale();
            m_BaseLabel = m_Label.text;

            ValueArea = MainMenuController.CreateRect("Value", Rect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            ValueArea.sizeDelta = new Vector2(juice.settingsValueWidth, size.y);
            ValueArea.anchoredPosition = new Vector2(-juice.buttonTextInset * 0.5f, 0f);

            m_Left = Arrow("Left", "<", TextAlignmentOptions.MidlineLeft, -1);
            m_Right = Arrow("Right", ">", TextAlignmentOptions.MidlineRight, 1);
            m_Value = MainMenuController.CreateText("Text", ValueArea, juice.headingFont, juice.settingsValueSize, juice.idle.foreground);
            MainMenuController.Stretch(m_Value.rectTransform, 40f);

            BuildValue();
            Refresh();
            ApplyColors();
        }

        /// <summary>Adds any extra value visuals (e.g. the slider bar) under <see cref="ValueArea"/>.</summary>
        protected virtual void BuildValue() { }

        /// <summary>Moves the value one step; return true if it changed.</summary>
        protected abstract bool Step(int direction);

        /// <summary>The value as the player reads it.</summary>
        protected abstract string Describe();

        /// <summary>Updates extra visuals after a value change.</summary>
        protected virtual void RefreshValue() { }

        /// <summary>Lets subclasses recolour extra visuals for focus.</summary>
        protected virtual void ApplyAccent(bool focused) { }

        /// <summary>Re-reads the value from the live settings.</summary>
        public void Refresh()
        {
            m_Value.text = Describe();
            RefreshLabel();
            if (Prompt != null)
                RefreshPrompt();
            RefreshValue();
        }

        // On a controller's own setup, rows that differ from All controllers get a dot after the label.
        private void RefreshLabel()
        {
            if (m_BaseLabel == null)
                return;
            bool differs = Entry != null && (Source is ControlsTarget controls && !controls.EditingDefault &&
                           ControlProfiles.HasOverride(controls.PadKey) &&
                           !Equals(Entry.GetValue(ControlProfiles.Default), Entry.GetValue(ReadTarget))
                           || Source is PendingTarget pending && pending.Differs(Entry));
            m_Label.text = differs ? m_BaseLabel + "  \u2022" : m_BaseLabel;
        }

        /// <summary>Hides the label and widens the value area to the whole row (tab-style rows).</summary>
        protected void UseWholeRow()
        {
            m_Label.gameObject.SetActive(false);
            ValueArea.sizeDelta = new Vector2(Rect.sizeDelta.x - Juice.buttonTextInset, ValueArea.sizeDelta.y);
        }

        public override void OnMove(AxisEventData eventData)
        {
            if (eventData.moveDir == MoveDirection.Left || eventData.moveDir == MoveDirection.Right) {
                Change(eventData.moveDir == MoveDirection.Right ? 1 : -1);
                eventData.Use();
                return;
            }
            base.OnMove(eventData);
        }

        public void OnSubmit(BaseEventData eventData) => Submit();

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && eventData.pointerPressRaycast.gameObject == m_Plate.gameObject)
                Submit();
        }

        /// <summary>Submit / click on the row. Steps forward by default; action rows open their screen.</summary>
        protected virtual void Submit() => Change(1);

        /// <summary>Acts as if the player pressed Submit on the row (used by its clickable prompt).</summary>
        internal void Press() => Submit();

        /// <summary>
        /// Shows a glyph prompt ("Open [A]") in the value area in place of the value text and arrows. The prompt
        /// comes from the menu's hint template so it follows the player's device.
        /// </summary>
        internal void UsePrompt(RectTransform prompt)
        {
            if (prompt == null)
                return;
            m_Value.gameObject.SetActive(false);
            m_Left.gameObject.SetActive(false);
            m_Right.gameObject.SetActive(false);
            Prompt = prompt;
            prompt.anchorMin = prompt.anchorMax = new Vector2(1f, 0.5f);
            prompt.pivot = new Vector2(1f, 0.5f);
            prompt.anchoredPosition = new Vector2(-Juice.settingsArrowWidth * 0.5f, 0f);
            RefreshPrompt();
        }

        /// <summary>The row's glyph prompt, if it uses one.</summary>
        protected RectTransform Prompt { get; private set; }

        /// <summary>Lets a row dim its prompt (e.g. Apply with nothing to apply).</summary>
        protected virtual void RefreshPrompt() { }

        /// <summary>Hides the ◀ ▶ arrows (rows that don't step).</summary>
        /// <summary>Hides the left arrow and turns the right one into a "goes to another screen" marker.</summary>
        protected void ShowOpenMarker(string glyph)
        {
            m_Left.gameObject.SetActive(false);
            m_Right.text = glyph;
        }

        protected void HideArrows()
        {
            m_Left.gameObject.SetActive(false);
            m_Right.gameObject.SetActive(false);
        }

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            m_Focused = true;
            ApplyColors();
            Focused?.Invoke(this);
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            base.OnDeselect(eventData);
            m_Focused = false;
            ApplyColors();
        }

        // Pointer hover moves focus, so mouse and pad never show two highlighted rows.
        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            if (IsInteractable() && EventSystem.current != null && PointerHover.Allowed)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            m_ScaleTween?.Kill();
            if (m_Focused) {
                m_Focused = false;
                ApplyColors();
            }
        }

        protected void Change(int direction)
        {
            if (!IsInteractable() || !Step(direction))
                return;
            Refresh();
            m_ScaleTween?.Kill();
            m_Value.transform.localScale = Vector3.one * Juice.ValueSettleFrom;
            m_ScaleTween = m_Value.transform.DOScale(1f, Juice.partIn).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
            ValueChanged?.Invoke(this);
        }

        /// <summary>
        /// A row with no plate and no value text, only its own visuals (the controller strip). Its arrows show in
        /// Cyan while it has focus.
        /// </summary>
        protected bool Bare { get; set; }

        private void ApplyColors()
        {
            if (Juice == null || m_Plate == null)
                return;
            if (Bare) {
                m_Plate.color = Color.clear;
                m_Value.gameObject.SetActive(false);
                m_Left.color = m_Right.color = Superficial35Palette.Primary;
                m_Left.gameObject.SetActive(m_Focused);
                m_Right.gameObject.SetActive(m_Focused);
                ApplyAccent(m_Focused);
                return;
            }
            var colors = m_Focused ? Juice.focused : Juice.idle;
            var back = colors.background;
            back.a = m_Focused ? 1f : Juice.idlePlateAlpha;
            m_Plate.color = back;
            m_Label.color = colors.foreground;
            m_Value.color = colors.foreground;
            m_Left.color = colors.foreground;
            m_Right.color = colors.foreground;
            ApplyAccent(m_Focused);
        }

        private TMP_Text Arrow(string name, string glyph, TextAlignmentOptions alignment, int direction)
        {
            var arrow = MainMenuController.CreateText(name, ValueArea, Juice.headingFont, Juice.settingsValueSize, Superficial35Palette.Text);
            var rect = arrow.rectTransform;
            rect.anchorMin = new Vector2(direction < 0 ? 0f : 0.8f, 0f);
            rect.anchorMax = new Vector2(direction < 0 ? 0.2f : 1f, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            arrow.alignment = alignment;
            arrow.text = glyph;
            arrow.raycastTarget = true;
            var click = arrow.gameObject.AddComponent<Button>();
            click.transition = Transition.None;
            click.navigation = new Navigation { mode = Navigation.Mode.None };
            click.onClick.AddListener(() => {
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(gameObject);
                Change(direction);
            });
            return arrow;
        }
    }

    /// <summary>A float/int slider: a row of pips (lit up to the value) with the number beside it.</summary>
    [AddComponentMenu("")]
    public sealed class SliderSettingRow : SettingRow
    {
        private Image[] m_Pips;
        private RectTransform m_PipRow;
        private bool m_Focused;

        private SettingSliderAttribute Slider => (SettingSliderAttribute)Entry.Widget;

        protected override void BuildValue()
        {
            var j = Juice;
            // Ticks fill the space between the left arrow and the number column, one per step, so every step
            // lights or dims exactly one tick. The gap shrinks with the ticks when there are many.
            float width = ValueArea.sizeDelta.x - j.settingsArrowWidth * 2f - j.settingsSliderNumberWidth - j.settingsSliderNumberGap;
            var slider = Slider;
            float step = slider.Step > 0f ? slider.Step : (slider.Max - slider.Min) / 20f;
            int count = Mathf.Clamp(Mathf.RoundToInt((slider.Max - slider.Min) / step), 1, 50);
            float gap = Mathf.Min(j.settingsPipGap, width / count * 0.25f);
            float pipWidth = (width - (count - 1) * gap) / count;
            var pips = MainMenuController.CreateRect("Pips", ValueArea, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            pips.sizeDelta = new Vector2(width, j.settingsPipSize.y);
            pips.anchoredPosition = new Vector2(j.settingsArrowWidth, 0f);
            m_PipRow = pips;
            m_Pips = new Image[count];
            for (int i = 0; i < count; i++) {
                var pip = MainMenuController.CreateRect("Pip", pips, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                pip.sizeDelta = new Vector2(pipWidth, j.settingsPipSize.y);
                pip.anchoredPosition = new Vector2(i * (pipWidth + gap), 0f);
                m_Pips[i] = MainMenuController.AddPlate(pip, Superficial35Palette.Primary, 1f, null);
            }

            // Number to the right of the pips, before the right arrow.
            var text = ValueText.rectTransform;
            text.anchorMin = new Vector2(0f, 0f);
            text.anchorMax = new Vector2(1f, 1f);
            text.offsetMin = new Vector2(j.settingsArrowWidth + width + j.settingsSliderNumberGap, 0f);
            text.offsetMax = new Vector2(-j.settingsArrowWidth, 0f);
            ValueText.alignment = TextAlignmentOptions.MidlineRight;
            LayoutForMaxLabel();
        }

        private bool AtMaxLabel =>
            !string.IsNullOrEmpty(Slider.MaxLabelKey) && Convert.ToSingle(Entry.GetValue(ReadTarget)) >= Slider.Max - 0.0001f;

        // At max with a label (Frame cap: Uncapped) the pips hide and the word centres like a choice value.
        private void LayoutForMaxLabel()
        {
            if (m_PipRow == null)
                return;
            bool label = AtMaxLabel;
            m_PipRow.gameObject.SetActive(!label);
            ValueText.rectTransform.offsetMin = new Vector2(
                Juice.settingsArrowWidth + (label ? 0f : m_PipRow.sizeDelta.x + Juice.settingsSliderNumberGap), 0f);
            ValueText.alignment = label ? TextAlignmentOptions.Midline : TextAlignmentOptions.MidlineRight;
        }

        protected override bool Step(int direction)
        {
            var slider = Slider;
            float current = Convert.ToSingle(Entry.GetValue(ReadTarget));
            float step = slider.Step > 0f ? slider.Step : (slider.Max - slider.Min) / 20f;
            float next = Mathf.Clamp(Mathf.Round((current + direction * step - slider.Min) / step) * step + slider.Min, slider.Min, slider.Max);
            if (Mathf.Approximately(next, current))
                return false;
            Entry.SetValue(WriteTarget, next);
            return true;
        }

        protected override string Describe()
        {
            float value = Convert.ToSingle(Entry.GetValue(ReadTarget));
            if (!string.IsNullOrEmpty(Slider.MaxLabelKey) && value >= Slider.Max - 0.0001f)
                return TextTables.Ui(Slider.MaxLabelKey).ToUpperForLocale();
            if (Slider.Percent)
                return TextTables.Ui("Settings.Percent", Mathf.RoundToInt(value * 100f));
            return Entry.Field.FieldType == typeof(int) ? Mathf.RoundToInt(value).ToString() : value.ToString("0.##");
        }

        protected override void RefreshValue()
        {
            LayoutForMaxLabel();
            PaintPips();
        }

        protected override void ApplyAccent(bool focused)
        {
            m_Focused = focused;
            PaintPips();
        }

        private void PaintPips()
        {
            if (m_Pips == null)
                return;
            float range = Slider.Max - Slider.Min;
            float t = range > 0f ? Mathf.Clamp01((Convert.ToSingle(Entry.GetValue(ReadTarget)) - Slider.Min) / range) : 0f;
            int lit = Mathf.RoundToInt(t * m_Pips.Length);
            // Lit pips take the row's text colour so they read on both the Ink and the Cyan plate.
            var on = m_Focused ? Juice.focused.foreground : Superficial35Palette.Primary;
            var off = Superficial35Palette.Black;
            off.a = m_Focused ? 0.25f : 0.6f;
            for (int i = 0; i < m_Pips.Length; i++)
                m_Pips[i].color = i < lit ? on : off;
        }
    }

    /// <summary>An On/Off bool.</summary>
    [AddComponentMenu("")]
    public sealed class ToggleSettingRow : SettingRow
    {
        protected override bool Step(int direction)
        {
            Entry.SetValue(WriteTarget, !(bool)Entry.GetValue(ReadTarget));
            return true;
        }

        protected override string Describe() =>
            TextTables.Ui((bool)Entry.GetValue(ReadTarget) ? "Settings.On" : "Settings.Off").ToUpperForLocale();
    }

    /// <summary>Picks one of a list (enum, or int index), wrapping around.</summary>
    [AddComponentMenu("")]
    public sealed class ChoiceSettingRow : SettingRow
    {
        protected override bool Step(int direction)
        {
            int count = Entry.OptionCount;
            if (count <= 1)
                return false;
            Entry.SetValue(WriteTarget, ValueAt(((Index() + direction) % count + count) % count));
            return true;
        }

        protected override string Describe()
        {
            int index = Index();
            if (Entry.Widget is SettingChoiceAttribute choice && index >= 0 && index < choice.OptionKeys.Length)
                return TextTables.Ui(choice.OptionKeys[index]).ToUpperForLocale();
            return Entry.GetValue(ReadTarget).ToString().ToUpperInvariant();
        }

        private int Index()
        {
            var value = Entry.GetValue(ReadTarget);
            var type = Entry.Field.FieldType;
            return type.IsEnum ? Array.IndexOf(Enum.GetValues(type), value) : Convert.ToInt32(value);
        }

        private object ValueAt(int index)
        {
            var type = Entry.Field.FieldType;
            return type.IsEnum ? Enum.GetValues(type).GetValue(index) : index;
        }
    }

    /// <summary>A string picked from a runtime list (<see cref="SettingOptionProviders"/>), wrapping around.</summary>
    [AddComponentMenu("")]
    public sealed class DynamicChoiceSettingRow : SettingRow
    {
        private readonly System.Collections.Generic.List<SettingOption> m_Options = new();

        private string ProviderId => ((SettingDynamicChoiceAttribute)Entry.Widget).ProviderId;

        protected override bool Step(int direction)
        {
            SettingOptionProviders.Fill(ProviderId, m_Options);
            if (m_Options.Count == 0)
                return false;
            int index = IndexOf((string)Entry.GetValue(ReadTarget));
            int next = index < 0 ? 0 : ((index + direction) % m_Options.Count + m_Options.Count) % m_Options.Count;
            if (next == index)
                return false;
            Entry.SetValue(WriteTarget, m_Options[next].Value);
            return true;
        }

        protected override string Describe()
        {
            SettingOptionProviders.Fill(ProviderId, m_Options);
            int index = IndexOf((string)Entry.GetValue(ReadTarget));
            if (index >= 0)
                return m_Options[index].Label.ToUpperForLocale();
            return m_Options.Count > 0 ? m_Options[0].Label.ToUpperForLocale() : "-";
        }

        // An empty or unknown saved value shows the first option (providers put "Auto" / "Native" there).
        private int IndexOf(string value)
        {
            for (int i = 0; i < m_Options.Count; i++)
                if (m_Options[i].Value == value)
                    return i;
            return m_Options.Count > 0 && string.IsNullOrEmpty(value) ? 0 : -1;
        }
    }

    /// <summary>A row that opens another screen (rebinding). Submit or click raises <see cref="SettingRow.Activated"/>.</summary>
    [AddComponentMenu("")]
    public sealed class ActionSettingRow : SettingRow
    {
        protected override void BuildValue() => HideArrows();

        // Right (or clicking the chevron) opens it too.
        protected override bool Step(int direction)
        {
            if (direction > 0)
                RaiseActivated();
            return false;
        }

        protected override void Submit() => RaiseActivated();

        protected override string Describe() => TextTables.Ui("Settings.Open").ToUpperForLocale();
    }

    /// <summary>Maps a <see cref="SettingKind"/> to its row component. Add a line here for a new widget kind.</summary>
    public static class SettingRowFactory
    {
        public static SettingRow Add(GameObject host, SettingKind kind) => kind switch {
            SettingKind.Slider => host.AddComponent<SliderSettingRow>(),
            SettingKind.Toggle => host.AddComponent<ToggleSettingRow>(),
            SettingKind.DynamicChoice => host.AddComponent<DynamicChoiceSettingRow>(),
            SettingKind.Action => host.AddComponent<ActionSettingRow>(),
            _ => host.AddComponent<ChoiceSettingRow>(),
        };
    }
}
