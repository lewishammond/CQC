# Input Glyphs

This assembly presents controller/keyboard glyphs in two ways:

- TMP text inserts through `<sprite>` tags.
- Standalone `Image` components that use direct sprite references.

It has no Localization dependency.

## Glyph catalog

Run **CQC > UI > Rebuild Input Glyph Catalog** after adding or changing a glyph. It scans every `.svg` and `.png` below `Assets/Sprites/UI/ControllerGlyps`, updates the catalog, and builds the TMP atlas at `Assets/Generated/InputGlyphs/ControllerGlyphsTMP.asset`.

The normal rebuild rasterizes vector art at 128px per glyph. For sharper glyphs, use **CQC > UI > Rebuild Input Glyph Catalog (High Quality 256px)**. This keeps the source artwork unchanged and rebuilds the atlas at twice the linear resolution. The atlas is larger in memory, so use the normal 128px option if the UI is only displayed at small sizes.

| Glyph set | Input System path | TMP sprite name |
| --- | --- | --- |
| Xbox | `<Gamepad>/buttonSouth` | `xbox_button_a` |
| PlayStation | `<Gamepad>/buttonSouth` | `playstation_cross` |
| Switch | `<Gamepad>/buttonSouth` | `switch_button_b` |
| KeyboardMouse | `<Keyboard>/enter` | `keyboard_enter` |

For standalone images, each entry references its source **Glyph**. For TMP text, every catalog entry references the generated TMP atlas and an internal sprite name. Do not hand-author TMP sprite tags or manually assign a TMP sprite asset.

## Player-bound components

Use these when the UI belongs to a particular player:

- `PlayerInputGlyphText`: assign **Text**, that player's **Player Input**, a **Catalog**, and a template. Write action tokens directly in the template:

  ```text
  Press [Input:UI/Select] to start
  ```

  The component resolves `UI/Select` from that player's `PlayerInput` and replaces the token with the correct TMP sprite tag.

- `MultiplayerEventSystemGlyphText`: same as `PlayerInputGlyphText`, but assign that player's **Multiplayer Event System** instead. The `PlayerInput` is found from its **Player Root** and re-resolved on refresh, so it works when the root is assigned after a player joins.

- `EventSystemGlyphText`: for single-player UI driven by a regular `EventSystem` + `InputSystemUIInputModule` (no `PlayerInput`). Assign **Text**, **Catalog**, and a template; **Event System** is optional (defaults to `EventSystem.current`). Tokens resolve against the input module's actions asset, and glyphs follow `LastUsedInputDevice`: the device that last performed any input action, in any asset (pointer movement alone doesn't count).

- `PlayerInputGlyphImage`: assign an **Image**, **Player Input**, **Catalog**, and an **Input Action Reference**. It displays only the icon for that player's current bound control.

## Generic components

Use these when no player has joined yet, or when advertising compatible controls:

- `GenericInputGlyphText`: assign a TMP text, catalog, action reference, and the **Glyph Sets** flags to advertise, such as Keyboard & Mouse, Xbox, and PlayStation. It replaces `[input]` in its template with the matching tag sequence. Tick **Follow Last Used Device** (or pass `followLastUsed` to `Configure`) to show only the last-used device's glyph instead, for prompts any device can answer, such as the results screen's Skip.
- `PromptClick`: put it on a hint's TMP text to make the prompt clickable. **Submit Focused** / **Cancel Focused** send that event to the focused control; **Event** calls its UnityEvent. Focus is restored first, since the click clears it.

- `GenericGlyphImage`: assigns one non-player-specific glyph to an `Image`, based on its configured glyph set and action reference.

## TMP Sprite Assets

`PlayerInputGlyphText` and `GenericInputGlyphText` assign the generated TMP atlas directly to their `TMP_Text`. Templates should contain only the friendly input tokens (`[Input:UI/Select]` or `[input]`); the implementation emits the TMP sprite tags internally.

The builder gives every glyph a cap-height baseline so a keycap aligns with adjacent text rather than sitting below it. Every glyph is rasterized at the same height (only the width follows the artwork's aspect ratio), so wide keycaps such as Space or Enter match the height of square buttons.

## Global control filter

Use the global filter to override active glyph UI at runtime:

```csharp
ControlGlyphs.ShowOnlyControlsFor(InputGlyphSet.PlayStation);
ControlGlyphs.ShowOnlyControlsFor(
    InputGlyphSet.KeyboardMouse | InputGlyphSet.Xbox);

ControlGlyphs.ShowAll();
```

All active glyph text and standalone-image components refresh when the filter changes. Generic components render only the selected flag families; player-bound components use the first selected family because they display one glyph. Call the desired override from your platform startup script.

## Controller-set colours

Set palette colours from the same startup script. Generic Gamepad follows Xbox automatically:

```csharp
ControlGlyphs.SetColor(InputGlyphSet.Xbox, new Color32(16, 124, 16, 255));
ControlGlyphs.SetColor(InputGlyphSet.PlayStation, new Color32(0, 112, 209, 255));
```

Colours apply to TMP sprite tags and standalone glyph images. Sets without a configured colour remain white.
