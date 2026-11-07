using System;
using CQC.Game.Localization;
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
        protected RectTransform ValueArea { get; private set; }
        protected TMP_Text ValueText => m_Value;

        private Image m_Plate;
        private TMP_Text m_Label;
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

        /// <summary>The live settings object the row edits.</summary>
        protected static object Target => GameSettingsHub.Current;

        internal void Build(MainMenuJuice juice, SettingEntry entry, Vector2 size)
        {
            Juice = juice;
            Entry = entry;
            Rect.sizeDelta = size;
            transition = Transition.None;

            m_Plate = MainMenuController.AddPlate(Rect, juice.idle.background, juice.idlePlateAlpha, juice.plateSprite);
            m_Plate.raycastTarget = true;
            targetGraphic = m_Plate;

            m_Label = MainMenuController.CreateText("Label", Rect, juice.headingFont, juice.settingsLabelSize, juice.idle.foreground);
            MainMenuController.Stretch(m_Label.rectTransform, juice.buttonTextInset);
            m_Label.rectTransform.offsetMax = new Vector2(-(juice.settingsValueWidth + juice.buttonTextInset), 0f);
            m_Label.alignment = TextAlignmentOptions.MidlineLeft;
            m_Label.text = TextTables.Ui(entry.LabelKey).ToUpperForLocale();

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
            RefreshValue();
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

        public void OnSubmit(BaseEventData eventData) => Change(1);

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && eventData.pointerPressRaycast.gameObject == m_Plate.gameObject)
                Change(1);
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
            if (IsInteractable() && EventSystem.current != null)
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

        private void Change(int direction)
        {
            if (!IsInteractable() || !Step(direction))
                return;
            Refresh();
            m_ScaleTween?.Kill();
            m_Value.transform.localScale = Vector3.one * Juice.settingsValueSettleFrom;
            m_ScaleTween = m_Value.transform.DOScale(1f, Juice.partIn).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
            ValueChanged?.Invoke(this);
        }

        private void ApplyColors()
        {
            if (Juice == null || m_Plate == null)
                return;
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
        private bool m_Focused;

        private SettingSliderAttribute Slider => (SettingSliderAttribute)Entry.Widget;

        protected override void BuildValue()
        {
            var j = Juice;
            int count = Mathf.Max(1, j.settingsPips);
            float width = count * j.settingsPipSize.x + (count - 1) * j.settingsPipGap;
            var pips = MainMenuController.CreateRect("Pips", ValueArea, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            pips.sizeDelta = new Vector2(width, j.settingsPipSize.y);
            pips.anchoredPosition = new Vector2(j.settingsArrowWidth, 0f);
            m_Pips = new Image[count];
            for (int i = 0; i < count; i++) {
                var pip = MainMenuController.CreateRect("Pip", pips, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                pip.sizeDelta = j.settingsPipSize;
                pip.anchoredPosition = new Vector2(i * (j.settingsPipSize.x + j.settingsPipGap), 0f);
                m_Pips[i] = MainMenuController.AddPlate(pip, Superficial35Palette.Primary, 1f, null);
            }

            // Number to the right of the pips, before the right arrow.
            var text = ValueText.rectTransform;
            text.anchorMin = new Vector2(0f, 0f);
            text.anchorMax = new Vector2(1f, 1f);
            text.offsetMin = new Vector2(j.settingsArrowWidth + width, 0f);
            text.offsetMax = new Vector2(-j.settingsArrowWidth, 0f);
            ValueText.alignment = TextAlignmentOptions.MidlineRight;
        }

        protected override bool Step(int direction)
        {
            var slider = Slider;
            float current = Convert.ToSingle(Entry.GetValue(Target));
            float step = slider.Step > 0f ? slider.Step : (slider.Max - slider.Min) / 20f;
            float next = Mathf.Clamp(Mathf.Round((current + direction * step - slider.Min) / step) * step + slider.Min, slider.Min, slider.Max);
            if (Mathf.Approximately(next, current))
                return false;
            Entry.SetValue(Target, next);
            return true;
        }

        protected override string Describe()
        {
            float value = Convert.ToSingle(Entry.GetValue(Target));
            if (Slider.Percent)
                return TextTables.Ui("Settings.Percent", Mathf.RoundToInt(value * 100f));
            return Entry.Field.FieldType == typeof(int) ? Mathf.RoundToInt(value).ToString() : value.ToString("0.##");
        }

        protected override void RefreshValue() => PaintPips();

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
            float t = range > 0f ? Mathf.Clamp01((Convert.ToSingle(Entry.GetValue(Target)) - Slider.Min) / range) : 0f;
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
            Entry.SetValue(Target, !(bool)Entry.GetValue(Target));
            return true;
        }

        protected override string Describe() =>
            TextTables.Ui((bool)Entry.GetValue(Target) ? "Settings.On" : "Settings.Off").ToUpperForLocale();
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
            Entry.SetValue(Target, ValueAt(((Index() + direction) % count + count) % count));
            return true;
        }

        protected override string Describe()
        {
            int index = Index();
            if (Entry.Widget is SettingChoiceAttribute choice && index >= 0 && index < choice.OptionKeys.Length)
                return TextTables.Ui(choice.OptionKeys[index]).ToUpperForLocale();
            return Entry.GetValue(Target).ToString().ToUpperInvariant();
        }

        private int Index()
        {
            var value = Entry.GetValue(Target);
            var type = Entry.Field.FieldType;
            return type.IsEnum ? Array.IndexOf(Enum.GetValues(type), value) : Convert.ToInt32(value);
        }

        private object ValueAt(int index)
        {
            var type = Entry.Field.FieldType;
            return type.IsEnum ? Enum.GetValues(type).GetValue(index) : index;
        }
    }

    /// <summary>Maps a <see cref="SettingKind"/> to its row component. Add a line here for a new widget kind.</summary>
    public static class SettingRowFactory
    {
        public static SettingRow Add(GameObject host, SettingKind kind) => kind switch {
            SettingKind.Slider => host.AddComponent<SliderSettingRow>(),
            SettingKind.Toggle => host.AddComponent<ToggleSettingRow>(),
            _ => host.AddComponent<ChoiceSettingRow>(),
        };
    }
}
