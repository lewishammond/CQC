---
name: taskboard
description: Read BEFORE adding, reading, updating or working on a task in the project's Task Board — the Markdown task files in `Tasks/` (T-0001-*.md) used by the Unity "Window > Task Board" window. Use when the user says "add that as a task", "make a task for…", "what tasks are open", "work on T-0042", mentions the task board, backlog, mockups/testing status, or when a session was opened with a task brief.
---

# Task Board

Tasks live in `Tasks/` at the Unity project root, one Markdown file each. The user manages them in the
Unity window **Window > Task Board**; you read and write the same files directly. The window watches the
folder, so your edits show up live.

## File format

`Tasks/<ID>-<slug>.md`, for example `Tasks/T-0042-shield-bar-flickers.md`:

```markdown
---
id: T-0042
title: Shield bar flickers on respawn
status: backlog
assignee: me
author: claude
created: 2026-12-02 10:00
updated: 2026-12-02 10:00
---

## Description

What and why.

## Acceptance

- How the user will know it is done.

## Claude log

## Feedback
```

- Front-matter is one `key: value` per line. Quote values containing `: ` or ` #`.
- Keys the window manages: `branch`, `session` (Claude session id), `worktree` (`yes`/`no`/blank = project
  default; whether Claude works in its own git worktree). Don't change them.
- `from: F-0001, F-0004` lists the player feedback a task came from (see below).
- Keep the section headings exactly as above (`## Description`, `## Acceptance`, `## Claude log`, `## Feedback`).
  Other sections are fine and are preserved.
- Timestamps use `yyyy-MM-dd HH:mm`, local time.

### Statuses

`backlog → mockup → mockup-review → in-progress → testing → done`

| You may set | When |
|---|---|
| `mockup-review` | You finished mockups in a mockup session |
| `testing` | You finished an implementation or feedback session |

**Never set `done`.** Only the user approves work (the window merges the branch for them).
Don't move a task the user owns (`assignee: me`) unless they ask.

## Adding a task

1. List `Tasks/*.md` and find the highest number for the prefix (default `T`, from `idPrefix` in
   `Tasks/taskboard.json`). The new id is that number + 1, zero-padded to four digits.
2. Write `Tasks/<ID>-<slug>.md`. The slug is the lower-case title with non-alphanumerics replaced by `-`, max 40 chars.
3. Set `status: backlog`, `assignee: me`, `author: claude`, `created` and `updated` to now.
4. Fill in Description and, where you can, Acceptance. Leave Claude log and Feedback empty.
5. Tell the user the id. Do not start the work: the user assigns it from the board.

## Player feedback (`Tasks/Feedback/`)

The user pastes what players said into the board's **Player feedback** tab. Each item is
`Tasks/Feedback/F-0001-slug.md`:

```markdown
---
id: F-0001
source: Discord
player: Kestrel
received: 2026-12-02
status: new            # new | triaged | dismissed
tasks:                 # task ids created from it, e.g. T-0005, T-0006
created: 2026-12-02 15:10
---

## Message

The player's words, untouched.

## Attachments

- attachment: Tasks/.media/F-0001/clip.mp4

## Triage

What happened to it and why.
```

**Triage** (the board opens a session with a brief, or the user asks "triage the player feedback"):
read every `status: new` item and the existing tasks, group duplicates, and propose tasks to the user.
Create tasks only after they agree. Each new task gets `from:` with the feedback ids and a short quote of
the player's words. Then set each feedback item to `triaged` with `tasks:` filled in, or `dismissed`, and add
a line under `## Triage`. Never edit `## Message`. A single item may hold several players' messages pasted
together, so split it into separate points.

## Task feedback and attachments

Feedback entries look like:

```markdown
### 2026-12-02 14:03 — me
The bar still flickers when two players respawn together.
- attachment: Tasks/.media/T-0042/gameplay-20261202-140211.mp4
- attachment: Tasks/.media/T-0042/screenshot-20261202-140305.png
```

Attachment paths are relative to the Unity project root. `Tasks/.media/` is git-ignored and exists only in
the main checkout, so it is not in a task worktree: use the absolute path the brief gives you. Read images
directly. You can't watch videos, so ask the user what to look for, or ask for a screenshot of the moment.

## Working a task (sessions opened from the board)

The board opens an interactive terminal session with a **brief** (`Tasks/.media/<ID>/runs/*.brief.md`).
The brief says which mode you are in (mockup, implement or feedback) and your working directory. With a worktree,
you also get a task branch. Without one, you work in the user's main checkout on their current branch: touch only
what the task needs, and commit only if the user asks.

- **Talk to the user.** This is interactive: ask before you guess on scope, look or behaviour, and check in on
  mockups or plans before you build.
- **Edit the task file in the main checkout** (absolute path in the brief), never the copy of `Tasks/` in a worktree.
- **Code goes in your working directory.** On a task branch, commit there with clear messages. Don't merge,
  push, switch branches or commit `Tasks/` changes from a worktree.
- **Mockups** go in `Tasks/.media/<ID>/mockups/` (images, HTML, short notes). Don't write feature code in a mockup session.
- Follow the project's own CLAUDE.md and skills for how to build, test and verify.
- **When you finish**, append a `### <timestamp>` entry under `## Claude log` with what you did, what the user
  should test, and any open questions. Then set the status as the table above says and update `updated:`.
