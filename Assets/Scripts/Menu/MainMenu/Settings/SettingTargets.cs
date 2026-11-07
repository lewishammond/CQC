using System.Collections.Generic;
using CQC.Game.Localization;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
using DG.Tweening;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.InputSystem.Utilities;
using CQC.Settings;
using UnityEngine;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>The settings object a row edits, and how to apply an edit live.</summary>
    public interface ISettingTarget
    {
        /// <summary>The object to read values from.</summary>
        object Read();

        /// <summary>The object to write to.</summary>
        object Write();

        /// <summary>Applies the edited values live (not saved).</summary>
        void Apply();
    }

    /// <summary>Rows for <see cref="GameSettings"/>: the one shared instance.</summary>
    internal sealed class GameSettingsTarget : ISettingTarget
    {
        public object Read() => GameSettingsHub.Current;
        public object Write() => GameSettingsHub.Current;
        public void Apply() => GameSettingsHub.Apply(GameSettingsHub.Current);
    }

    /// <summary>
    /// Rows for settings marked <see cref="SettingRequiresConfirmAttribute"/> (display mode, resolution, monitor).
    /// Stepping them only changes a pending copy; nothing happens on screen until the player picks Apply, which then
    /// asks Keep / Revert.
    /// </summary>
    internal sealed class PendingTarget : ISettingTarget
    {
        private readonly List<SettingEntry> m_Entries = new();
        private readonly GameSettings m_Pending = new();

        public void Track(SettingEntry entry) => m_Entries.Add(entry);

        public object Read() => m_Pending;
        public object Write() => m_Pending;

        // Nothing applies live; the Apply row does.
        public void Apply() { }

        /// <summary>True when <paramref name="entry"/>'s pending value differs from the applied one.</summary>
        public bool Differs(SettingEntry entry) =>
            !Equals(entry.GetValue(m_Pending), entry.GetValue(GameSettingsHub.Current));

        public bool AnyPending
        {
            get
            {
                foreach (var entry in m_Entries)
                    if (Differs(entry))
                        return true;
                return false;
            }
        }

        /// <summary>Drops pending edits: the rows show the applied values again.</summary>
        public void Sync()
        {
            foreach (var entry in m_Entries)
                entry.SetValue(m_Pending, entry.GetValue(GameSettingsHub.Current));
        }

        /// <summary>Copies the pending values into the live settings and returns the values they replaced.</summary>
        public Dictionary<SettingEntry, object> Commit()
        {
            var old = new Dictionary<SettingEntry, object>();
            foreach (var entry in m_Entries) {
                old[entry] = entry.GetValue(GameSettingsHub.Current);
                entry.SetValue(GameSettingsHub.Current, entry.GetValue(m_Pending));
            }
            return old;
        }
    }

    /// <summary>"Apply display changes": greyed until a display row has a pending change.</summary>
    [AddComponentMenu("")]
    internal sealed class ApplyPendingRow : SettingRow
    {
        private PendingTarget Pending => (PendingTarget)Source;

        protected override void BuildValue() => HideArrows();

        // Greyed while nothing is waiting to be applied.
        protected override void RefreshPrompt()
        {
            if (Prompt.TryGetComponent(out CanvasGroup group))
                group.alpha = Pending.AnyPending ? 1f : 0.35f;
        }

        protected override bool Step(int direction)
        {
            if (direction > 0)
                Submit();
            return false;
        }

        protected override void Submit()
        {
            if (Pending.AnyPending)
                RaiseActivated();
        }

        protected override string Describe() =>
            Pending.AnyPending
                ? TextTables.Ui("Settings.Apply").ToUpperForLocale()
                : "<alpha=#60>" + TextTables.Ui("Settings.Apply").ToUpperForLocale();
    }

    /// <summary>
    /// Rows for <see cref="PlayerControlSettings"/>: either the default controls or the controls of the pad driving the
    /// menu. A pad without its own controls shows the default ones; its first edit gives it its own copy.
    /// </summary>
    internal sealed class ControlsTarget : ISettingTarget
    {
        /// <summary>Edit the default controls rather than the pad's own.</summary>
        public bool EditingDefault = true;

        /// <summary>The <see cref="ControlPads.KeyFor"/> key of the pad driving the menu.</summary>
        public string PadKey;

        public object Read() => EditingDefault ? ControlProfiles.Default : ControlProfiles.Resolve(PadKey);

        public object Write() => EditingDefault || string.IsNullOrEmpty(PadKey) ? ControlProfiles.Default : ControlProfiles.GetOrCreateOverride(PadKey);

        public void Apply() => ControlProfiles.NotifyChanged();

        /// <summary>Resets what is being edited: the default controls to the C# defaults, or the pad back to the default.</summary>
        public void Reset()
        {
            if (EditingDefault || string.IsNullOrEmpty(PadKey))
                ControlProfiles.ResetDefault();
            else
                ControlProfiles.RemoveOverride(PadKey);
        }
    }

    /// <summary>
    /// The Controls tab's controller strip: ALL CONTROLLERS, then each connected controller by name
    /// ("Xbox Controller #1", "Keyboard"). Left / right picks whose setup the rows below edit; moving onto a
    /// controller gives it a short rumble so the player knows which one it is.
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class ControlsProfileRow : SettingRow
    {
        private const float k_RumbleStrength = 0.35f;
        private const float k_RumbleSeconds = 0.2f;

        private const float k_FontScale = 0.8f;
        private const float k_Underline = 4f;

        private readonly List<InputDevice> m_Devices = new();
        private readonly List<TMP_Text> m_Tabs = new();
        private RectTransform m_Clip;
        private RectTransform m_Content;
        private RectTransform m_Underline;
        private bool m_Focused;

        private ControlsTarget Controls => (ControlsTarget)Source;

        // Looks like the category strip: plain tab words, the picked one white with a Cyan underline. The words sit
        // in a clipped band between the arrows and slide so the picked one is always in view.
        protected override void BuildValue()
        {
            UseWholeRow();
            Bare = true;
            var j = Juice;
            m_Clip = MainMenuController.CreateRect("Tabs", ValueArea, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            m_Clip.sizeDelta = new Vector2(ValueArea.sizeDelta.x - j.settingsArrowWidth * 2f, ValueArea.sizeDelta.y);
            m_Clip.anchoredPosition = new Vector2(j.settingsArrowWidth, 0f);
            m_Clip.gameObject.AddComponent<RectMask2D>();
            m_Content = MainMenuController.CreateRect("Content", m_Clip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            m_Content.sizeDelta = new Vector2(0f, ValueArea.sizeDelta.y);
            m_Underline = MainMenuController.CreateRect("Underline", m_Content, new Vector2(0f, 0.5f), new Vector2(0f, 1f));
            MainMenuController.AddPlate(m_Underline, Superficial35Palette.Primary, 1f, null).raycastTarget = false;
        }

        protected override void RefreshValue() => Layout();

        protected override void ApplyAccent(bool focused)
        {
            m_Focused = focused;
            Layout();
        }

        private void Layout()
        {
            if (m_Content == null)
                return;
            var j = Juice;
            CollectDevices();
            int count = m_Devices.Count + 1;
            while (m_Tabs.Count < count) {
                var tab = MainMenuController.CreateText("Tab", m_Content, j.headingFont, j.settingsTabFontSize * k_FontScale, Superficial35Palette.TextMuted);
                tab.alignment = TextAlignmentOptions.MidlineLeft;
                tab.raycastTarget = false;
                var r = tab.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
                r.pivot = new Vector2(0f, 0.5f);
                m_Tabs.Add(tab);
            }
            int selected = Selected();
            float x = 0f, selectedX = 0f, selectedWidth = 0f;
            for (int i = 0; i < m_Tabs.Count; i++) {
                var tab = m_Tabs[i];
                bool shown = i < count;
                tab.gameObject.SetActive(shown);
                if (!shown)
                    continue;
                tab.text = (i == 0 ? TextTables.Ui("Settings.Profile.All") : NameOf(m_Devices[i - 1])).ToUpperForLocale();
                bool picked = i == selected;
                tab.color = picked ? Superficial35Palette.White : Superficial35Palette.TextMuted;
                float width = tab.preferredWidth;
                tab.rectTransform.sizeDelta = new Vector2(width, ValueArea.sizeDelta.y);
                tab.rectTransform.anchoredPosition = new Vector2(x, 0f);
                if (picked) {
                    selectedX = x;
                    selectedWidth = width;
                }
                x += width + j.settingsTabSpacing;
            }
            float total = x - j.settingsTabSpacing;
            m_Content.sizeDelta = new Vector2(total, m_Content.sizeDelta.y);
            m_Underline.sizeDelta = new Vector2(selectedWidth, k_Underline);
            m_Underline.anchoredPosition = new Vector2(selectedX, -j.settingsTabFontSize * k_FontScale * 0.5f - 4f);

            // Keep the picked tab in view: start-aligned when everything fits, else slide just enough.
            float view = m_Clip.sizeDelta.x;
            float offset = 0f;
            if (total > view)
                offset = Mathf.Clamp(selectedX + selectedWidth * 0.5f - view * 0.5f, 0f, total - view);
            m_Content.anchoredPosition = new Vector2(-offset, 0f);
        }

        protected override bool Step(int direction)
        {
            CollectDevices();
            int count = m_Devices.Count + 1;
            int next = ((Selected() + direction) % count + count) % count;
            if (next == 0) {
                Controls.EditingDefault = true;
            } else {
                var device = m_Devices[next - 1];
                Controls.EditingDefault = false;
                Controls.PadKey = ControlPads.KeyFor(device);
                if (device is Gamepad pad) {
                    pad.SetMotorSpeeds(k_RumbleStrength, k_RumbleStrength);
                    DOVirtual.DelayedCall(k_RumbleSeconds, () => { if (pad.added) pad.SetMotorSpeeds(0f, 0f); }, ignoreTimeScale: true);
                }
            }
            return true;
        }

        protected override string Describe() => string.Empty;

        private int Selected()
        {
            if (Controls.EditingDefault)
                return 0;
            for (int i = 0; i < m_Devices.Count; i++)
                if (ControlPads.KeyFor(m_Devices[i]) == Controls.PadKey)
                    return i + 1;
            return 0;
        }

        // Keyboard first (if any), then every connected gamepad in connection order.
        private void CollectDevices()
        {
            m_Devices.Clear();
            if (Keyboard.current != null)
                m_Devices.Add(Keyboard.current);
            foreach (var pad in Gamepad.all)
                m_Devices.Add(pad);
        }

        private static string NameOf(InputDevice device)
        {
            if (device is Keyboard)
                return TextTables.Ui("Settings.Profile.Keyboard");
            int number = Gamepad.all.IndexOf(p => p == device) + 1;
            string key = PlayerInputGlyphResolver.DetectGlyphSet(device) switch {
                InputGlyphSet.Xbox => "Settings.Pad.Xbox",
                InputGlyphSet.PlayStation => "Settings.Pad.PlayStation",
                InputGlyphSet.Switch or InputGlyphSet.Switch2 => "Settings.Pad.Switch",
                _ => "Settings.Pad.Generic",
            };
            return TextTables.Ui(key, number);
        }

        /// <summary>The line under the strip: what the rows edit, in plain words.</summary>
        public static string NoteFor(ControlsTarget controls)
        {
            if (controls.EditingDefault || string.IsNullOrEmpty(controls.PadKey))
                return TextTables.Ui("Settings.Profile.NoteAll");
            return TextTables.Ui(ControlProfiles.HasOverride(controls.PadKey)
                ? "Settings.Profile.NoteOwn"
                : "Settings.Profile.NoteShared");
        }
    }
}
