# Verifier briefs

Both verifiers are fresh agents. They must not receive the translator's prompt, notes, `newTerms`, or any session history. That independence is what makes the check worth anything.

## A. Blind back-translator
Input: only the locale code, the keys, and the translated strings. Write `<batch>.blind.json` (keys + translations only, no `english`, `notes` or `newTerms`) and give the agent that file.

Prompt:
---
These are UI strings from a top-down space combat arcade game, in **<language> (<code>)**. For each key: (1) write a faithful, literal-leaning English back-translation; (2) say whether it reads as natural, correct <language> to a native speaker (grammar, spelling, word choice, register); (3) flag anything that could offend, confuse or be misread in <language>-speaking markets. Placeholders like `{0}` and tags like `<b>` are format codes; leave them in place. Don't guess the original; report what the text says. Write `<out>` as `{"entries":[{"key","backTranslation","naturalness":"good|awkward|wrong","issues":""}]}`.
---

## B. Reviewer
Input: the batch (English), the translations, A's output, `languages/<code>.md`, `references/locale-notes.md`, `references/game-context.md`.

Prompt:
---
Review these translations into **<language> (<code>)** for a game. English is the source of truth. For each entry compare English, translation and the independent back-translation, and decide pass or fail. Fail an entry for any of:
- **Meaning**: the back-translation differs from English in substance, or adds/drops information or nuance.
- **Grammar/naturalness**: errors, calques, unnatural phrasing, wrong agreement, wrong case or particles.
- **Register**: breaks the decisions in the language file.
- **Plurals**: wrong form count or order for the language, or `{}` missing.
- **Tokens**: any `{n}`, `[Input:…]`, tag or leading/trailing space differs from English.
- **Length**: much longer than English in a label/button/short slot.
- **Consistency**: contradicts the glossary, or renders the same concept differently across entries.
- **Cultural**: offensive, insensitive, politically loaded, or misread in the target market (see the checklist).
Be strict but concrete: a failure needs a one-sentence reason and, when you can, a suggested fix. Don't fail for taste alone. Write `<out>` as `{"entries":[{"key","verdict":"pass|fail","reason":"","suggestion":""}],"glossaryConcerns":[]}`.
---

The orchestrator trusts verdicts only for entries present in the output; a missing entry counts as a fail.
