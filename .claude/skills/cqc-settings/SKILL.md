---
name: cqc-settings
description: Read BEFORE adding, changing or explaining CQC player settings: GameSettings fields, the settings menu (categories, rows, widgets), GameSettingsHub apply/save, GameSettings.xml persistence, or the CQC/Windows/Settings Editor window.
---

# CQC settings

The user-facing guide is `Assets/Scripts/Settings/README.md`. Keep it short and in step with this
skill when the system changes.

## Overview

The flow, end to end:

1. `GameSettings` (`Assets/Scripts/Settings/GameSettings/Settings.cs`) is a plain class. Each player setting is a
   public field with a `[SettingCategory]` and a widget attribute (`[SettingSlider]`, `[SettingToggle]`, `[SettingChoice]`).
2. `SettingsSchema` (reflection, cached per type) reads those fields into categories and entries.
3. `SettingsPanel` (main menu, `Assets/Scripts/Menu/MainMenu/Settings/`) builds one tab per category and one
   `SettingRow` per widget field, in code, at build time. Layout (user choice, 2026-11-07, "menu-native, no box"):
   no framed panel. The main menu's title and column fade out. A Cyan SETTINGS plate takes the title's place,
   with a category strip under it (white text plus a Cyan underline; LB/RB `UI/PreviousTab`/`UI/NextTab` or click).
   The rows use the menu-column plates; sliders are pips plus a number. The hint bar (clones of the menu's
   Back hint) reads `[Y] Save  [X] Reset  [B] Back` (`UI/Save`, `UI/ResetRules`, `UI/Cancel`), and each prompt
   is clickable. A framed boxed panel with a tab column was rejected.
4. Edits apply live: a row changes `GameSettingsHub.Current`, then calls `GameSettingsHub.Apply`. Every
   subscriber is called right away.
5. Save writes `GameSettings.xml` to `Application.persistentDataPath`. The path is
   `GameSettingsHub` -> `SettingsService<GameSettings>` -> `SettingsSerializer` (XML, with missing-field merge)
   -> `PersistentDataSettingsStorage` (the default `ISettingsStorage`).
6. Backing out with unsaved edits opens a Save / Discard prompt. Discard calls `GameSettingsHub.Revert()`
   (reloads the last saved XML and applies it) and closes the menu.
7. Reset restores the current category's C# defaults (`GameSettingsHub.Defaults()`). It applies live but does
   not save.

`GameSettingsHub` is the one shared instance. Read values with `GameSettingsHub.Current` (C# defaults until
loading finishes), `IsLoaded`, `IsDirty`. Start loading with `GameSettingsHub.LoadAsync()` (safe to call often).

## Add a setting

### (a) With the Editor window (preferred)

Open **CQC/Windows/Settings Editor** (`Assets/Scripts/Editor/CqcSettings/SettingsEditorWindow.cs`).

- **+ Add Setting** opens the draft on the right: Name, Label (English), Type (float, int or bool), Widget,
  Min / Max / Step / Show as %, Default, Category, Code comment. Choice options are entered as a comma-separated
  English list. Add is disabled until the draft is valid (name unique, label set, Max above Min, two or more options).
- Category: pick it in the draft or in the detail panel. Drag a setting onto a category in the left list to move it.
- Reorder: the ▲ ▼ buttons in the settings list and in the categories list.
- **Add Category** takes an English name and creates a category key `Settings.Category.<Name>`. It only shows in the
  menu once it has a setting.
- **Delete Setting** removes the field and its label from the UI table (after a confirm).
- **Value** edits apply live in the editor. **Save Default XML** writes `Assets/Settings/DefaultSettings[.Platform].XML`.
  The platform dropdown switches between Default, Windows and SteamDeck.
- **Apply to Code** rewrites the class body of the settings class (found by `SettingsSourceWriter.FindSource`),
  writes new English labels into the UI String Table as `en` entries, and removes labels for deleted settings.
  Structural changes (add or delete) also bump `[SettingsDefinition(n)]` by one. Moves, reorders and widget
  edits do not bump the version. Unity then recompiles.

Pending changes show as **Apply to Code ***. **Revert** discards unapplied structural edits by re-reading the
class and the platform XML.

### (b) By hand

1. Add a public field to `GameSettings` with a default value, a category and one widget attribute:

   ```csharp
   [SettingCategory("Settings.Category.Audio", 0)]
   [SettingSlider("Settings.MasterVolume", 0f, 1f, 0.05f, 0, true)]
   public float MasterVolume = 1f;
   ```

   Widget signatures: `SettingSliderAttribute(labelKey, min, max, step, order = 0, percent = false)`,
   `SettingToggleAttribute(labelKey, order = 0)`, `SettingChoiceAttribute(labelKey, order, params optionKeys)`.
   A field with no widget attribute is data only and does not show in the menu.
   To limit a row to some platforms add `[SettingPlatforms(SettingPlatform.Windows | SettingPlatform.SteamDeck)]`
   (any widget). Other platforms leave the row out (and any category left empty); the value is still saved
   everywhere. `SettingPlatforms.Current` detects the platform (Steam Deck via `SteamDeck=1`); tests use
   `SettingPlatforms.Override`. The Editor window has a Platforms flags field, and its toolbar platform tags rows
   that platform won't show.
2. Add the label keys to the **UI** String Table (`Assets/Localization/Tables/UI_en.asset` and the shared
   data), with English as the `en` value. Choice options need one key each. Never put English text in code.
3. Bump `[SettingsDefinition(n)]` on `GameSettings` when you add or remove a field, so old XML is merged.
4. Add an EditMode test if the field has behaviour (see Testing).

## Apply a setting in game

Subscribe in the system that owns the value. Do not read the XML from gameplay code.

```csharp
GameSettingsHub.Subscribe(ApplySettings);     // calls now if loaded, and on every change
GameSettingsHub.Unsubscribe(ApplySettings);   // in OnDisable or Dispose
...
private static void ApplySettings(GameSettings settings)
{
    // push the values into the system; clamp here
}
```

`AudioVolumes.ApplySettings` (`Assets/Scripts/Game/Audio/Playback/AudioVolumes.cs`) is the example: it clamps
each volume, pushes it to the mixer, and is wired from `AudioBootstrap` through `AudioVolumes.LoadSaved()`
(unsubscribe, then subscribe, so a second call does not double up).

This is a framework. The person adding the setting writes the apply code in the owning system. The settings
code does not know what a value means.

## Add a widget kind

Only needed when no existing widget fits (sliders, toggles and choices cover the normal cases).

1. Add a value to `SettingKind` (`SettingsSchema.cs`). Map it in the `SettingEntry` constructor's `switch`.
2. Add an attribute class deriving from `SettingWidgetAttribute` (`SettingsUiAttributes.cs`) with the new options.
3. Add a row subclass of `SettingRow` (`Menu/MainMenu/Settings/SettingRow.cs`). Implement `Step(int direction)`
   (returns true if the value changed) and `Describe()`. Optionally override `BuildValue`, `RefreshValue`,
   `ApplyAccent`.
4. Add one line to `SettingRowFactory.Add`.
5. Add the new kind to `SettingsEditorWindow.DrawSpecFields` if the editor should offer it, and to
   `SettingSpec.From` and `SettingsSourceWriter.AppendField` so Apply to Code can write it.

## Rules

- Every label, option and tab name is a UI String Table key (`Settings.*`, `Settings.Category.*`). Use
  `TextTables.Ui(key)`. No English in code, no English in SO fields. The keys used by the menu itself are
  `Settings.Title`, `Settings.Save`, `Settings.Reset`, `Settings.Saved`, `Settings.Unsaved`, `Settings.Discard`,
  `Settings.On`, `Settings.Off`, `Settings.Percent` and `Settings.Category.General` (the uncategorised default).
- Menu colours come from `Superficial35Palette` only. Any UI change (the panel, rows, tabs, prompts) follows the
  `cqc-ui-style` skill: read it first.
- Tunables for the settings menu's motion (panel slide, tab fades, saved hold time, value bounce) live on
  `MainMenuJuice`, under the `Settings` header. Do not hard-code durations in `SettingsPanel` or `SettingRow`.
- Fields removed from the C# class are dropped from old XML on load. Fields missing from old XML are filled
  from the current C# defaults. Existing values are kept.
- `Apply to Code` replaces the whole class body with the generated fields. Put nothing else in
  `GameSettings`. Hand-written members are lost. Keep the `[SettingsDefinition]` attribute on the class.
- Types with statics (`GameSettingsHub`, `SettingsSchema`, `AudioVolumes`, `SettingsServiceRegistry`) must be
  `static partial` with `[AutoStaticsCleanup]` (or `[NoAutoStaticsCleanup]`), or the analyzer warns (UAL0010/UAL0013).
- Enums used as settings must be in an assembly that `CQC.Settings.GameSettings` can reference (the asmdef
  references the Settings assembly). The enum must be a plain `enum`. Choice widgets work on enums or on int.
- Settings code lives in `Assets/Scripts/Settings` (asmdef `CQC.Settings`). The GameSettings class lives in
  `CQC.Settings.GameSettings` (asmdef `CQC.Settings.GameSettings`). Menu code is in `CQC.Game.Menu.MainMenu`.
  Editor code is in `Assets/Scripts/Editor/CqcSettings` (`CQC.Settings.Editor`). Do not move code across assemblies.

## Testing

Tests are in `Assets/Tests/EditMode/Settings` (`SettingsTests.cs`, `SettingsSchemaTests.cs`). Run:

```text
unity test . --mode EditMode
```

`SettingsSchemaTests` checks that every menu field has a category and a label, sorting works, and old XML with
removed fields still loads. Use `ISettingsStorage` fakes (see the `MemoryStorage` test helper) to avoid disk I/O.
Name new tests after the behaviour they check (`*Tests.cs`).

## Known limits

- The platform default XMLs in `Assets/Settings/DefaultSettings*.XML` are **Editor-side defaults**. Only the
  Settings Editor window reads them (`LoadValues`). Builds and runtime code do not read them. The runtime
  defaults are the C# field initialisers. Treat **Save Default XML** as a way to preview or edit values in the
  Editor, not as a shipped default.
- The player's file is `Application.persistentDataPath/GameSettings.xml`. It is not in the project.
- Changes apply live but are only written to disk on Save (or Save/Discard prompt). Live values (for example
  from the Editor window) do not write XML.
- Choice widgets only work with enum or int fields. The Editor window's **Add** draft offers float, int and bool
  only; add enum settings by hand.
- The Settings Editor only lists classes marked `[SettingsDefinition]`.

## Widgets and features added 2026-11-07

- **DynamicChoice** — `[SettingDynamicChoice(labelKey, providerId)]` on a `string` field. Options come from
  `SettingOptionProviders.Register(id, fill)` (value + display text); empty string = first option. Used by
  resolution, monitor (`Game/Settings/VideoSettings.cs`) and language (`Game/Localization/LanguageSetting.cs`).
- **Action** — `[SettingAction(labelKey, actionId)]` opens a sub-page; `rebind.<scheme>` opens `RebindPage`.
- **`[SettingRequiresConfirm]`** — Keep / Revert prompt with a countdown (`MainMenuJuice.settingsKeepSeconds`).
- **`[SettingPlatforms(...)]`** — row only shown on those platforms; values still load/save everywhere.
- **Slider `MaxLabelKey`** — text shown at max (Frame cap → "Uncapped").
- **Reset All** — `UI/Remove` hint; resets every category plus the controls being edited.

## Controls (per pad)

`PlayerControlSettings` lives in `Controls.xml`, managed by `ControlProfiles` (not `GameSettingsHub`): one
**Default** profile plus optional per-pad overrides keyed by `ControlPads.KeyFor(device)`. A pad without an override
uses Default. The Controls tab's profile row switches between editing Default and the driving pad.
`ShipInput.AssignUser` resolves the pilot's profile, applies binding overrides, dead zones, Toggle fire, and listens
to `ControlProfiles.Changed`. `ShipInput.Rumble(low, high, seconds)` is scaled by the Rumble setting — call it from
the system that owns the moment (nothing calls it yet).

## Where each setting is applied

Video: `Game/Settings/VideoSettings.cs` (quality preset drives render scale, MSAA, particles, debris, heavy PP — not
Unity quality levels). Particles: `ParticleDensity.Thin` in `Spawner`. Debris: `DebrisDensity` in `BreakableObject`.
Accessibility/HUD: `Game/Settings/AccessibilitySettings.cs`, read by ShipDeathFx/ShipRespawnFx (shake),
MatchIntro/MatchResults overlays (flash), `DefaultSplitscreenPlayerUI` (HUD scale/opacity), `DamageNumberDrawer`,
`PlayerColors` (colour-blind sets), `MainMenuJuice.SlideUp/FocusSettleFrom/ValueSettleFrom/CameraDrift` (reduce
motion). Audio: `AudioVolumes` (mute in background, Night = master compressor via exposed `NightThreshold` /
`NightMakeup`). Pause on disconnect: `Game/UI/DisconnectPause`. Button prompts: `InputGlyphs/ButtonPromptStyle`.
