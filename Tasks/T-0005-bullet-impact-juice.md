---
id: T-0005
title: Bullet impact juice
status: testing
assignee: claude
author: claude
created: 2026-12-02 22:10
updated: 2026-12-02 23:05
session: da5361e8-9fc5-454c-80e0-df550550641f
worktree: no
---

## Description

Jack's feedback: hits need more punch: hit sparks, small camera shake per viewport, hit flash and sound. No hit-stop/slow-mo (multiplayer rule).

## Acceptance

- Hits on ships, shields and rocks read clearly in split-screen
- No timeScale changes
- User playtests

## Claude log

### 2026-12-02 23:05
Implemented the approved preview (mockups/impact-preview.html).
- Shake per viewport: each player camera now listens on a private impulse channel as well as the shared one. Hull and shield hits jolt only the victim's view, and the shooter gets a small tap. Bots and bystanders don't shake. Everything still scales with the Screen Shake setting. (`ShipCameraShake`, `SplitscreenCameraManager`, coordinator binding)
- Surfaces: shots now know whether they hit a hull, a shield or something solid (`ImpactSurface`, `ImpactReceiver.Surface`, reported by `ShipHealth`).
- Sparks: `Assets/Data/Weapons/BulletImpactJuice.asset` holds the tuning. Hull hits keep the orange blast and add hot white/gold sparks. Shield hits get mint/cyan sparks that glance along the bubble, plus a rim-coloured light pop, and no blast. Rocks, walls and props get grey dust, clay chips and a few small sparks, and no blast.
- Hull punch: flash hold 0.04 to 0.06, light 1.5 to 2.2, kick 0.18 to 0.22, victim shake 0.25 to 0.35. Shield tuning is in ShipShieldJuice (hit light, hit/break shake, shooter tap).
- Sound: new cues BulletHitShield (ElectricalSFX02/05/09) and BulletHitConfirm (bleep11/12, plays on the shooter's own ship). BulletHitRock now uses Stone07/12/13. Wired on Ship-Aries and Ship-Draco.
- Also fixed (agreed in session): the sound-library move had broken 81 cue clips because their .meta files were never committed. I restored those clips with their original GUIDs and un-ignored them in .gitignore, and reverted the pruned Addressables Audio group. All sounds should work again.
- No timeScale changes. Compiles with 0 warnings. EditMode CQC.Game.Ship.Tests: 150/150 passed, including the new ImpactSurfaceTests.

To test (2+ local players):
- Shoot hulls, shields and rocks. Check each reads clearly and looks different in split-screen.
- Only the victim's view should jolt and the shooter's should tap. A third player's view must stay still even when close by.
- Listen for the hit-confirm bleep in the shooter's view, the shield zap and the stone thuds. I picked these clips by name and length without hearing them, so swap any you don't like in the cue assets.
- Also check that other sounds (engines, explosions, flags, UI) play again after the clip restore.

Open questions: are the shake strengths right (ShipHitJuice.shake/shooterShake, ShipShieldJuice.hitShake/breakShake/shooterShake)? Should the orange blast also play on rocks (BulletImpactJuice.blastOnSolid)?

## Feedback
