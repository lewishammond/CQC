---
name: cqc-localise
description: >
  Translate CQC's player-facing text into another language and add it to the Unity Localization
  String Tables, with independent verification. English in the UI/Content tables is always the
  source of truth. Use whenever the user wants to add a language, translate or localise the game,
  update or re-check an existing translation after English changed, review translation quality or
  cultural fit, or mentions i18n/l10n, locales, "French/German/Japanese/etc. version", or missing
  translations — even if they never say "skill". Not for adding English text to tables (that is
  the localisation-tables-only workflow) or font/TMP setup (use unity:localization).
---

# CQC localisation

Produces natural, culturally appropriate translations — meaning, grammar and tone, not word swaps — checks them with agents that never saw the translator's reasoning, then writes them into the Unity String Tables.

**English is the source of truth.** Never edit `*_en` tables or change English meaning. If English looks wrong (typo, ambiguity, missing context), list it for the user and translate the text as written.

## Pipeline

```
Export English ─▶ Translate ─▶ Verify (blind back-translation, then review) ─▶ Fix loop ─▶ Import
```

Use `Agent` with a fresh general-purpose agent for every translator and verifier call (never `fork`): a fork inherits this context and defeats the independence the verification depends on. Hand each agent only the files named below.

### 0. Prepare
- Confirm the target locale code with the user if unclear (Unity codes: `fr`, `de`, `ja`, `pt-BR`, `zh-Hans`, `es-MX`…). Regional variants matter; ask rather than guess.
- Check `unity pipeline list`. Editor open → drive it through `unity command eval` / `unity recompile`; never close it. Closed → batchmode (see the unity-cli memory rules).
- Read `references/locale-notes.md`. If `languages/<code>.md` does not exist, create it from `references/language-file-template.md`, and ask the user the few decisions only they can make (formality register, regional variant, any names to keep in English). Save the answers there; later runs reuse them.

### 1. Export
```
unity command eval --code 'return CQC.Editor.Localization.TranslationExchange.Export("<code>");'
```
Writes `Temp/Localise/<code>/source.json` with entries that are `new` or `stale` (English changed since the last import). `edited` entries (changed by hand in the table) are skipped unless the user wants them redone — call `Export("<code>", true)`. `Export("<code>", true, true)` re-exports everything, for a full re-review. (`languages/` and `references/` paths in this skill are relative to `.claude/skills/cqc-localise/`.) Report the counts to the user.

### 2. Translate
Split entries into batches of ~40, grouped by table and key prefix (e.g. all `MatchResults.*` together) so related strings share context; keys carry real context ("Unit.Distance", "backHintText"). Per batch spawn a translator agent with the prompt in `references/translator-brief.md`, giving it the batch file, `references/game-context.md`, `languages/<code>.md` and `references/locale-notes.md`. It writes `Temp/Localise/<code>/draft-<n>.json`.

### 3. Verify
Two fresh agents per batch — see `references/verifier-brief.md`:
1. **Blind back-translator** gets only the target-language strings and keys — no English. It returns an English rendering and flags anything ungrammatical, unnatural or culturally risky. Not seeing the source is the point: it reads the translation like a player would.
2. **Reviewer** gets English, translation, and the back-translation, and returns a pass/fail verdict per entry with reasons (meaning, grammar, register, plural forms, tokens, length, glossary consistency, cultural sensitivity).

### 4. Fix loop
Failed entries go to a new translator agent with English, the failed attempt and the reviewer's notes, then through verification again. Stop after 3 rounds; entries still failing are **not imported**. List them for the user with the disagreement. Never lower the bar to finish.

### 5. Import
Merge passing entries into `Temp/Localise/<code>/translations.json` (`{"locale": "<code>", "entries": [{"table","key","translation"}]}`), then:
```
unity command eval --code 'return CQC.Editor.Localization.TranslationExchange.Import("<code>");'
```
It creates the locale and tables if missing, rejects entries whose `{n}` placeholders, `[Input:…]` tokens or rich-text tags differ from English (plural form counts may differ), and records a manifest in `Assets/Localization/Translations/` so later runs spot stale or hand-edited entries. Re-translate any `REJECTED` lines. Then run `unity command menu --path "CQC/Localization/Check Tables"` and `unity recompile`, and confirm zero warnings.

### 6. Report
Counts imported, unresolved entries, English issues noticed, new decisions saved to `languages/<code>.md`, and follow-ups: fonts (CJK, Thai, Arabic/Hebrew RTL need TMP font fallbacks and RTL support — hand off to `unity:localization` and `unity:optimize-text-mesh-pro`), and UI overflow worth a look on-screen (German, Finnish and Russian run long). Do not commit; the working tree has unrelated changes.

## Why the checks are shaped this way
- A translator checking its own work repeats its own blind spots, so verification uses agents without its context.
- Back-translation without the source catches meaning drift and awkward phrasing that a side-by-side read glosses over.
- Placeholders and tags are checked by code, not judgement, because one lost `{0}` breaks the screen at runtime.
