# Game context for translators

CQC is a top-down, local-multiplayer space combat game: players fly ships with destructible hulls and weapons in arenas, in short matches with scoring, awards and a results screen. Tone: punchy, arcade, friendly rivalry. Not grim, not military-realistic.

## Text types (key prefixes hint at which)
- **Buttons, prompts, hints** (`backHintText`, `Join*`): short imperative. Must fit on one line.
- **Match results / awards** (`MatchResults.*`, `Award.*`): titles are punchy labels; details are fragments with numbers.
- **Content** (`GameModeDescription.*`, `Map.*`): names are brandable — adapt for feel, not literally. `shortName` entries are tiny abbreviations (e.g. "3L"); keep them equally tiny.
- **Callsigns**: a callsign is a player's short arcade handle, like a pilot nickname.

## Never translate or alter
- `{0}`, `{1:00}`, `{0:N0}`, `{}` inside plural forms, `[Input:UI/Cancel]`, `[input]`, `<sprite…>`, `<size=…>`, `<mspace=…>` and any other tag. Keep tags around the same words; move them if grammar demands.
- Spaces that carry meaning: entries like `, ` and ` or ` are list joiners; keep leading/trailing spaces.
- Number-only or symbol-only entries (`99:59`, `-`, `{0}:{1:00}`): copy unchanged unless the locale's convention differs, and say so in `notes`.

## Plurals
Smart Strings use `{0:plural:form1|form2}`. Supply the number of forms the language's CLDR plural rule needs, in CLDR order, with `{}` standing for the number. See `locale-notes.md`.

## Product name
"CQC" is a development name. Do not add it to player-facing text beyond what English already does.
