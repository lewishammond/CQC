# Input Glyphs

This assembly renders TextMeshPro sprite tags inside localized text. It supports both player-specific prompts and generic join prompts.

## One-time setup

1. Create an asset with **Assets > Create > CQC > UI > Input Glyph Catalog**.
2. Assign the TMP Sprite Asset containing the controller/keyboard icons to each target `TMP_Text`, or configure it as a TMP fallback sprite asset.
3. In the catalog, add a glyph entry for every icon. `Control Path` uses Input System paths and `Sprite Name` must exactly match the sprite name in the TMP Sprite Asset.

Example entries for a submit/join button:

| Glyph Set | Control Path | Sprite Name |
| --- | --- | --- |
| Xbox | `<Gamepad>/buttonSouth` | `Xbox_A` |
| PlayStation | `<Gamepad>/buttonSouth` | `PS_Cross` |
| Switch | `<Gamepad>/buttonSouth` | `Switch_B` |
| KeyboardMouse | `<Keyboard>/enter` | `Keyboard_Enter` |

Unity treats `buttonSouth` as a logical position. The catalog determines its displayed label: Xbox A, PlayStation Cross, and Switch B in the example above.

## Player-specific prompt

Use `LocalizedInputGlyphText` on a TMP object belonging to one player.

1. Assign the target **Text** and that player's **Player Input**.
2. Assign the shared **Input Glyph Catalog**.
3. Select the **Localized String** table entry.
4. Add an **Input Token**:
   - **Token:** `[input:Submit]`
   - **Action:** the `InputActionReference` for the action to display.
   - **Fallback Text:** optional text if no icon is configured.

The localization entry can then be written naturally in every language:

```text
Press [input:Submit] to start
```

The component resolves the player's own cloned `PlayerInput.actions`, so split-screen players can show different current bindings. It refreshes when the player changes control schemes and when an action's bindings change. Call `Refresh()` after a custom rebinding flow if its UI applies overrides outside the standard Input System notification path.

## Generic join prompt

Use `GenericInputGlyphText` when no player exists yet, or when the prompt should advertise multiple ways to join.

1. Add it to a TMP object and assign **Text**, the **Input Glyph Catalog**, and a **Localized String**.
2. Use a localization entry such as:

```text
Press [input:Join] to join
```

3. Add one **Generic Input Token**:
   - **Token:** `[input:Join]`
   - **Separator:** ` / `
   - **Glyphs:** add `PlayStation`, `Xbox`, `Switch`, and `KeyboardMouse` entries, using the paths in the catalog table above.

On PC, with no platform override, this renders the complete configured sequence (for example Cross / A / B / Enter) without checking whether any controller is connected.

## Platform-required glyphs (`MustShow`)

Use the catalog's **Platform Glyph Overrides** list for a platform where certification requires its icon family regardless of the player's active controller.

| Runtime Platform | Glyph Set |
| --- | --- |
| PlayStation platform | PlayStation |
| Xbox platform | Xbox |
| Switch platform | Switch |

At runtime:

- `catalog.MustShow(InputGlyphSet.PlayStation)` returns `true` only when the current platform mandates PlayStation glyphs.
- Player-specific prompts use the required glyph set even if their `PlayerInput` currently uses keyboard.
- Generic prompts show only the required platform glyph instead of their PC-style mixed sequence.
- With no override, the player-specific prompt follows that player's actual control scheme and generic prompts show every configured glyph.

## Adding more bindings

Add catalog entries for the control paths used by the input actions: for example `<Gamepad>/buttonWest`, `<Gamepad>/rightTrigger`, `<Keyboard>/e`, and `<Mouse>/leftButton`. Use an `Input Token` per placeholder in the localized sentence; placeholders are not Smart String variables, so `[input:ActionName]` avoids a conflict with Localization Smart String braces.
