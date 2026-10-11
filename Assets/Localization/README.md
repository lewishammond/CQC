# Localisation: putting text on screen

Every player-visible string lives in a **String Table**. Code, prefabs and assets only hold a *reference* to a
table entry. To change wording (or translate it), edit the table — never a script or an inspector string field.

- Open the tables: **Window ▸ Asset Management ▸ Localization Tables**
- Two collections:
  - **UI** — menus, HUD, loading screen, button prompts, shared words.
  - **Content** — game modes, maps, map variants, ships.
- Preview another language in the Editor: **Window ▸ Asset Management ▸ Localization Scene Controls** ▸ *Active Locale*.
  Pick **Pseudo-Locale (en-XA)** to spot untranslated text: everything that comes from a table turns *[Àççéñţéð]* and
  longer; anything still plain English is hard-coded somewhere.

## Key names

`Area.Thing.Detail`, PascalCase, no spaces. Examples: `BotSetup.StartMatch`, `MapSelect.LockedFullGame`,
`Map.Asteroids.Description`. Fill in the **Comment** for each entry (where it shows, max length, what `{0}` is) —
translators only see the table.

---

## 1. A fixed label (text never changes at runtime)

1. Add an entry to the **UI** table, e.g. `PlaylistMenu.Title` = `Playlist`.
2. Select the TextMeshPro (or UI Text) object.
3. **Add Component ▸ Localization ▸ Localize String Event**.
4. **String Reference**: pick table `UI`, entry `PlaylistMenu.Title`.
5. **Update String** event: `+`, drag the same object in, choose `TextMeshProUGUI ▸ text` (dynamic string).
   Set the dropdown on the left to **Editor And Runtime** so it updates while you edit.

Shortcut for many labels at once: **CQC ▸ Localization ▸ 2. Localize Static Labels** does steps 1–5 for every
fixed label in all scenes and prefabs, and lists the ones it skipped.

## 2. Text that code sets

Add a `LocalizedString` field and resolve it where the code used to build the string:

```csharp
using CQC.Game.Localization;           // Resolve(), LocaleEvents
using UnityEngine.Localization;        // LocalizedString

[SerializeField, Tooltip("{0} is the player count. Edit the text in the UI string table.")]
private LocalizedString playersFormat = new();

private void OnEnable()  => LocaleEvents.Changed += Refresh;   // redraw when the language changes
private void OnDisable() => LocaleEvents.Changed -= Refresh;

private void Refresh()
{
    playersLabel.text = playersFormat.Resolve(count);           // fills {0}
}
```

Then, on the component in the scene/prefab, click the field and pick (or **+ create**) the table entry.

Rules:
- Never write `label.text = "Some English"` or `$"Score: {n}"`. Always go through a table entry.
- Pass numbers/names as arguments (`Resolve(a, b)`), don't concatenate translated pieces —
  word order differs between languages.
- Upper-casing for style: use `text.ToUpperForLocale()`, not `ToUpperInvariant()`.

### Shared text no single component owns

For words used by several systems (release names, list separators, player ranges) add the entry to the **UI** table
and read it by key: `TextTables.Ui("Players.Range", min, max)`. Keep these few; prefer a serialized field.

## 3. Numbers, plurals and options (Smart Strings)

Tick **Smart** on the entry in the table, then:

| Need | Entry text |
|---|---|
| Plain value | `Needs {0} more to start: add bots.` |
| Plural | `{0:plural:{} match|{} matches}` |
| Two values | `{0} / {1}` |
| Yes/No | `{0:cond:On|Off}` |

Plain `{0}` works without ticking Smart; plurals and conditions need it. Each language writes its own plural forms.

## 4. Game modes, maps, variants, ships

These are ScriptableObjects in `Assets/Data`. Their name/description fields are `LocalizedString`s pointing at the
**Content** table. On the asset, click the field ▸ pick the entry, or **+** to create `Map.<Name>.Description` etc.
Map tags are a list; add one entry per tag.

## 5. Enum names (map size, bot difficulty)

The component that shows the enum has a list of `LocalizedString`s in enum order (e.g. **Size Names** on
*Map Details Panel*, **Difficulty Names** on *Bot Setup Controller*). Add an element when the enum gains a value.

## 6. Button prompts and glyphs

Text may contain `[Input:UI/Submit]` tokens and `<sprite ...>` / `<size=...>` tags. They are replaced with
controller glyphs *after* translation. **Translations must keep every token exactly as written** (they can move it
within the sentence). Mention this in the entry's Comment. **CQC ▸ Localization ▸ Check Tables** flags a
translation that lost a token.

## 7. Adding a language

1. **Window ▸ Asset Management ▸ Localization Tables ▸ Locale Generator**: add the locale.
2. In each collection (UI, Content), add the new locale's table (Missing Tables ▸ Create).
3. Translate in the table window, or export/import CSV (collection asset ▸ ⋮ ▸ Export/Import ▸ CSV) or Google Sheets.
4. Run **CQC ▸ Localization ▸ Check Tables** until it reports `COMPLETE`.
5. CJK languages need a font with those glyphs (Oxanium is Latin-only): add a font Asset Table with a
   `LocalizedTmpFont` per locale before shipping one.

The game picks its language at startup from `-language=<code>` on the command line, else the system language,
else English.

## Checklist before committing UI work

- [ ] No new `.text = "..."` or interpolated English in code.
- [ ] Every new entry has a Comment.
- [ ] Pseudo-Locale shows no plain-English text on the screens you touched.
- [ ] **Check Tables** reports no gaps.
