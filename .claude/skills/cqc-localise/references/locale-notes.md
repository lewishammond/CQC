# Locale notes

## Plural forms for `{n:plural:a|b|…}` (SmartFormat, CLDR order)
| Language group | Forms | Order |
|---|---|---|
| ja, zh, ko, vi, th, id | 1 | other |
| en, de, nl, sv, it, es, pt-PT, tr, el, hu, fi, nb | 2 | one \| other |
| fr, pt-BR | 2 | one (0 and 1) \| other |
| ru, uk, pl | 3 | one \| few \| many |
| cs, sk | 3 | one \| few \| other |
| ar | 6 | zero \| one \| two \| few \| many \| other |

If unsure, check SmartFormat's rule for the language; a wrong count shows the wrong word at runtime.

## Register and address
Decide once per language and record it in `languages/<code>.md`: French tu/vous, German du/Sie, Spanish tú/usted, Japanese です/ます vs plain, Korean 해요 vs 합쇼, etc. Arcade-game UI usually takes the informal-friendly register players in that market expect from games; confirm with the user.

## Script and layout
- CJK, Thai, Devanagari, Arabic, Hebrew need TMP font fallbacks (glyph coverage). Hand off to `unity:localization`.
- Arabic/Hebrew are right-to-left and need shaping/RTL support that TMP does not give by default. Flag it; the import alone does not make them playable.
- German, Finnish, Russian, Portuguese run ~30% longer than English; Chinese/Japanese run shorter but taller. Short labels need short wording.

## Cultural sensitivity checklist
- Idioms, puns, sports/pop-culture references: replace with an equivalent effect, not a literal rendering.
- Gender: prefer gender-neutral phrasing for the player (imperatives, "you"); avoid assuming gendered roles.
- Violence is cartoon space combat; keep that register, don't intensify or soften it.
- Region and politics: names of countries/regions/languages, flags, maps, religious or historical references; use the locale's neutral standard form (e.g. zh-Hans vs zh-Hant).
- Colours, gestures and symbols with different meanings, where text refers to them.
- Slang and profanity: avoid terms with unintended offensive readings in that locale; check short names and abbreviations for accidental words.
- Honorifics and inclusive-language norms of the locale (e.g. German/French/Spanish gender forms) per the user's decision.
- Number, time and unit conventions come from format placeholders; don't hard-code separators.
