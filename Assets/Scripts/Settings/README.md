# CQC Settings: user guide

Player settings are fields on `GameSettings`. Each one with a widget attribute shows up in the main menu's
Settings screen, in the category you give it. Changes apply live and are saved to `GameSettings.xml` when the
player presses Save.

To show a setting only on some platforms, set **Platforms** in the Settings Editor (or add
`[SettingPlatforms(SettingPlatform.Windows)]` by hand). Its value is still saved on every platform.

For the full reference (apply code, widget kinds, rules), see the skill
`.claude/skills/cqc-settings/SKILL.md`.

## Add a setting

Easiest: open **CQC/Windows/Settings Editor**, press **+ Add Setting**, fill in the name, English label, type,
widget, range, default and category, then press **Apply to Code**. Unity recompiles, and the label is written
to the UI String Table.

By hand, in `Assets/Scripts/Settings/GameSettings/Settings.cs`:

```csharp
[SettingCategory("Settings.Category.Audio", 0)]
[SettingSlider("Settings.MasterVolume", 0f, 1f, 0.05f, 0, true)]
public float MasterVolume = 1f;
```

Then add the label keys to the UI String Table with English text. Do not write English in code.

## Make it do something

The system that owns the value subscribes to it:

```csharp
GameSettingsHub.Subscribe(ApplySettings);
GameSettingsHub.Unsubscribe(ApplySettings);
```

The settings code does not decide what a value means. Whoever adds the setting writes the apply code.
`AudioVolumes` is the example.

## Rules

- All player-facing text is a UI String Table key. No English in code.
- Use `Superficial35Palette` colours and the `cqc-ui-style` guide for any menu change.
- Remove a field from the class and it is dropped from saved files. Add one and it takes its C# default.
  Bump `[SettingsDefinition]` when you add or remove a field.
- `Apply to Code` rewrites the whole class body, so keep only settings fields in `GameSettings`.

## Known limits

- The `Assets/Settings/DefaultSettings*.XML` files are for the Settings Editor only. Builds do not read them.
- Saved settings live in `Application.persistentDataPath/GameSettings.xml`.
- Enum settings must be added by hand.

## More

New widget kinds (dynamic choices, action rows, keep/revert confirm, platform filter, per-pad controls) and where
each setting is applied are listed in `.claude/skills/cqc-settings/SKILL.md`.
