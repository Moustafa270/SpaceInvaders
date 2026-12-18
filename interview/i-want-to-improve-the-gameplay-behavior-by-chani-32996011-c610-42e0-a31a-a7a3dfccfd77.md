---
sessionID: ses_d76cc9106ffeJR9x0BVvdqm8mb
baseMessageCount: 15
updatedAt: 2026-12-18T13:05:52.741Z
version: 1.0
date_created: 2026-12-18
owner: agent
tags: [spec, diagnostic]
consumedState: 571b5f854eafacf3cf8665c6a46eaba0d841ca487fa9406f70c3f708dcc8d8fe
ideaHash: 5bf23c996094e4c2c5a103ab4bfd4e0cd2cbb55f4ec71164d4f5344e09328870
status: complete
---

# spawn-timing-clutter-mothership-fix

## Current spec

# Introduction

Improve gameplay readability from wave 3 onward by changing enemy spawn pacing, stopping ordinary enemies from continuously descending off-screen, preventing the two boss mothership-class entities from appearing together, and reassessing mothership visual/collision size. The change is limited to spawn timing/patterns, enemy movement lifetime, and boss scheduling; it does not redesign weapons, scoring, art assets, or the wave HUD. Next step: implement this spec in `EnemyWaveDirector`/`Invader`/`ShipCatalog` (alive-count cap gate, staggered hold rows, boss exclusion/deferral, and 20-30% enlargement of both bosses), recompile with no Console errors, then playtest waves 1-5+ per Sections 6 and 10 and tune the cap/row/boss constants before updating `docs/tuning-and-debugging.md`.

Current causes found in code: `BuildQueue()` queues `Min(3 + wave, 8)` squads from wave 2 onward (6 squads at wave 3, 8 at wave 5+), inserts one Carrier mid-queue from wave 3, and the spawn timer (`Random.Range(1.6f, 3.2f)` shrinking by wave) dequeues the next squad regardless of how many invaders are already alive. Normal `Descend`/`Sine`/`DiveColumn` invaders fly to the bottom and despawn with no penalty, so successive squads stack in the same vertical space and overlap on screen.

## 1. Purpose & Scope

- **Audience:** the developer implementing the change in `Assets/Scripts`, and a playtester validating waves 1-5 in the Unity Editor.
- **In scope:** formation spawn pacing and concurrency from wave 3+; whether/how long ordinary invaders remain on screen; scheduling/exclusion between the capital mothership crosser and the carrier boss; mothership size presentation.
- **Out of scope:** new enemy types, weapons, pickups, scoring values, scenes, save data, networking, audio assets, or replacing the existing `EnemyWaveDirector` partial-class structure.
- **Assumptions to confirm in this interview:** exactly which behaviours may still leave the screen (divers, fleeing cowards, carrier minis, capital crosser), and which boss pair must never overlap.

## 2. Definitions

- **Wave director:** `EnemyWaveDirector` (`EnemyWaveDirector.cs`, `.Formations.cs`, `.Bosses.cs`, `.Combat.cs`), which owns the spawn queue, `AllInvaders`, and wave-finished detection.
- **Capital mothership / crosser:** `EnemyType.Capital` with `EnemyArchetype.Mothership`; a random `Meridian`/`Sovereign` hull from `ShipCatalog.Motherships`, spawned by `SpawnCapital()` crossing horizontally at `y = 3.8`.
- **Carrier / mother dreadnought:** `EnemyType.Carrier` with `EnemyArchetype.MotherCarrier` (Ironhold); a `Holder` boss inserted mid-queue from wave 3 by `BuildQueue()` and spawned by `SpawnCarrier()` once per wave.
- **Mystery UFO:** separate bonus saucer (`MysteryUfo`); not a mothership, but `SpawnCapital()` already defers 5s while it is active.
- **Clutter:** multiple squads sharing the screen at overlapping x/y positions so individual invaders are hard to target.
- **Stay on screen:** an invader stops descending at a hold position above the player and remains there until killed (subject to the exceptions decided in Q1), instead of escaping off the bottom.

## 3. Requirements, Constraints & Guidelines

- **REQ-001**: From wave 3 onward, spawning must be gated by an alive-count cap: while `AliveCount` is at or above a named tunable cap constant, the next queued formation is not spawned. `AliveCount` counts every alive invader (regulars, bosses, carrier minis, Sweep and Hold squads); no category is exempt. The gate only pauses the existing spawn timer; when the count falls below the cap, spawning resumes on the current randomised interval (no immediate bypass spawn and no additional minimum inter-squad gap required by this spec). Waves 1-2 keep the existing timer-based spawning without this cap. The cap is an existing-style tunable constant near the current spawn-interval/queue constants, tuned in playtest.
- **REQ-002**: Regular-squad invaders must no longer keep descending until they escape off the bottom, from wave 1 onward. They must settle at assigned hold rows on screen and remain until killed, keeping their existing horizontal motion (straight/sine) while stopping only vertical descent; their attacks remain the existing front-bomb drops, with no new individual holder-style shooting. Hold rows are staggered per squad in the upper band: each new squad takes the next free row, forming distinct lines rather than converging on one shared row. Rows sit in the upper band near the existing Holder heights (about y 1.4-2.3, staggered within/above that range, playtest-tuned) and clear of the capital crossing at y=3.8. When every staggered hold row is occupied, regular formation spawns pause until a held invader is killed and a row frees. Hold-until-killed applies to Descend/Sine/DiveColumn regulars. Divers, fleeing cowards, carrier minis and the capital crosser keep their current dive/flee/cross behaviour; Sweep squads keep their current sweep-and-exit behaviour and existing wave 4+ Hold squads keep their hold-then-resume-descending behaviour. The capital mothership and carrier must never be simultaneously active: a blocked boss spawn is deferred (not silently dropped) until the active boss is killed or leaves, and a deferred Carrier must still spawn later in the same wave.
- **REQ-003**: Wave completion must still work under REQ-002: a wave finishes only when the queue is empty and no in-scope invaders remain alive (`IsWaveFinished` semantics preserved); held invaders must be killable so a wave can never soft-lock with unkillable shielded/armored enemies.
- **REQ-004**: The capital mothership and the carrier must never be simultaneously active. A blocked spawn must be deferred (not silently dropped) until the active boss is killed or leaves, preserving each boss's normal once-per-period/wave cadence; a deferred Carrier must still spawn later in the same wave and must not be lost from the queue. While a Carrier is deferred, regular squads keep spawning (still subject to the REQ-001 congestion gate) until the capital is gone.
- **REQ-005**: Both mothership-class bosses must be moderately enlarged, about 20-30% linear scale up for both, playtest-tuned: the capital mothership (Meridian/Sovereign) and the carrier (Ironhold). Visual scale and `HalfExtents`/bomb-drop behaviour must be changed together so the visible hull and hitbox agree (`ShipCatalog.MothershipHalfExtents` currently returns `(2.5, 0.9)` Meridian / `(2.5, 1.0)` Sovereign; carrier half-extents are `(0.78, 1.88)` in `SpawnCarrier()`), and enlargements must still fit the capital's side-crossing path and the carrier's hold band (see CON-002).
- **REQ-006**: Wave 1's fixed Line/Vee/Line queue and wave 1-2 formation pacing must not regress: hold-until-killed applies from wave 1, but sparse early queues and the congestion gate must not spawn a crowd during the first seconds of a wave or change formation unlocks.
- **REQ-007**: Existing special behaviours must keep working: armored elites (HP 3, crack/shrink/speed-up), shielded cycling, coward flee + bonus, dive-column trigger (`DiveTriggerY = 2.2`), carrier mini launches (already capped at `AllInvaders.Count < 14`), holder shooting, and capital bomb spread/smoke at half health. Divers, fleeing cowards, carrier minis and the capital crosser keep their current dive/flee/cross behaviour; Sweep squads keep sweep-and-exit and existing Hold squads keep hold-then-resume-descending (see REQ-002).
- **CON-001**: Unity/C# project; implement inside the existing `EnemyWaveDirector` partial classes and `Invader` behaviour switch. No new scenes, prefabs, or packages are required by this spec.
- **CON-002**: Respect existing screen bounds from `GameManager` (`TopY`/`BottomY` from camera orthographic size, `HalfWidth` from aspect); staggered hold rows sit in the upper band near the existing Holder heights (about y 1.4-2.3) and must stay clear of the player line (`PlayerStartY = -3.90`, `GroundY = -4.62`), the top spawn band, and the capital crossing at y=3.8.
- **CON-003**: No automated test framework is present in `Packages/manifest.json` and no project test scripts were found under `Assets/`; validation for this change is manual Editor playtest (see Section 6), unless the user later asks to add tests.
- **SEC-001**: No security, network, persistence, or input-trust surface changes; do not alter `PlayerPrefs` high-score handling.
- **GUD-001**: Prefer reusing each behaviour's existing horizontal motion (straight/sine) and the existing front-bomb drops for held regular squads, rather than converting them to individual Holder-style shooters; reuse the Holder pattern only where it already exists (existing Hold squads and the carrier boss).
- **GUD-002**: Tune with named constants/thresholds near their current counterparts (`DescentSpeedFactor`, queue count, spawn interval) so wave 3+ behaviour can be adjusted from playtest without hunting literals.

## 4. Interfaces & Data Contracts

Verified existing contracts (no new external API is introduced by this spec):

- `EnemyWaveDirector.StartWave(int waveNumber)`: clears invaders, calls `BuildQueue()`, sets initial `spawnTimer = 0.8f`, resets carrier-per-wave flag; `capitalTimer` is reset to `30f` only on wave 1.
- `EnemyWaveDirector.BuildQueue()`: formation pool by wave (`Line`/`Vee` always; `Sine` wave 2+; `Dive` wave 3+; `Sweep`/`Hold` wave 4+); no-repeat pick guard; Carrier inserted at `kinds.Count / 2` when `wave >= 3`.
- `EnemyWaveDirector.Update()`: dequeues via `SpawnNext()` when `spawnTimer <= 0`, then resets timer to `Random.Range(1.6f, 3.2f) * Max(0.6, 1 - (wave-1)*0.05)`; despawns invaders below `BottomY - 1.3` (plus capital side-exit and fleeing exits); drops front bombs; ticks carrier minis and capital bombs/smoke.
- `IsWaveFinished => waveRunning && queue.Count == 0 && AllInvaders.Count == 0`; `AliveCount => AllInvaders.Count`. `GameManager.Update()` advances the wave when this becomes true.
- `SpawnCapital()`: returns early if a capital is alive; defers with `capitalTimer = 5f` while `MysteryUfo.IsActive`; spawns at `side * (HalfWidth + 2.4), y=3.8`, HP `Min(60, 36 + wave*2)`, waypoint exit at `-side * (HalfWidth + 3.5)`; next timer `Random.Range(50, 80)`.
- `SpawnCarrier()`: once per wave via `carrierSpawnedThisWave`; HP `Min(24, 12 + (wave-1)*2)`, `HoldY = 2.3`, `HoldTime = 14`, mini timer `4s` then every `6s` while holding and `AliveCount < 14`.
- `Invader` behaviours (`EnemyBehavior`): `Descend`, `Sine`, `Waypoint`, `DiveColumn`, `Diver`, `Holder`, `Flee`; `Holder` descends to `HoldY`, strafes/shoots, then resumes `Descend` after `HoldTime` — the current resume-descent step is the behaviour REQ-002 must change for in-scope invaders.
- `BossName`/`BossHealthFraction`: capital takes HUD priority over carrier, so simultaneous bosses currently mask the carrier's health bar.

Target contract (proposed, tuned in playtest): before `SpawnNext()` dequeues, the director checks congestion and holds the queue head while the screen is too full; before `SpawnCapital()`/`SpawnCarrier()`, the director checks the Q2 boss-exclusion rule and defers with a retry timer instead of spawning.

## 5. Acceptance Criteria

- **AC-001**: Given wave 3 or higher and a screen already at/above the congestion threshold, When the spawn timer expires, Then the next queued formation is not spawned until the alive count falls below the threshold.
- **AC-002**: Given an in-scope ordinary invader (per Q1), When it reaches its hold position, Then it stops descending, remains on screen, and does not despawn at `BottomY`.
- **AC-003**: Given a wave whose queue is empty, When every in-scope invader has been killed (not escaped), Then `IsWaveFinished` becomes true and `GameManager` starts the next wave.
- **AC-004**: Given one mothership-class boss is active (pair per Q2), When the other boss's spawn becomes due, Then it does not appear on screen and is deferred until the active boss dies or leaves.
- **AC-005**: Given the capital mothership on screen, When the player screenshots it beside the carrier/player ship, Then its visible hull and hitbox match the enlarged/approved size from REQ-005 and bombs still drop from its underside.
- **AC-006**: Given waves 1-2 played start to finish, When compared with current builds, Then pacing, formation unlocks, and wave completion feel unchanged except for any intentionally shared hold/gating behaviour.
- **AC-007**: Given shielded, armored, coward, diver, sweep, holder, carrier-minis, and capital spread-bomb scenarios, When each is triggered, Then their existing behaviours in REQ-007 still occur and no wave soft-locks.
- **AC-008**: Given pause, player death/respawn, and game-over during a held/gated wave, When play resumes or restarts, Then no invaders duplicate, spawn timers do not burst-spawn the whole queue, and `ClearAll()`/`StartWave()` reset the new gates.

## 6. Test Automation Strategy

- No project tests or Unity Test Framework package were found, so this change uses structured manual PlayMode validation in the Unity Editor rather than adding a test framework.
- Playtest checklist: waves 1, 2, 3, 4, and 5+; idle-player wave (invaders hold, nothing escapes except Q1 exceptions); forced boss-overlap attempt by reaching wave 3+ with the capital timer due while the carrier is alive; kill/escape each boss and confirm the deferred boss then spawns.
- Observe live state via `EnemyWaveDirector.AllInvaders`/`AliveCount` in the Inspector/debugger, HUD wave text, and Boss HUD (`BossName`/`BossHealthFraction`), plus before/after screenshots at wave 3+ for clutter and mothership size.
- Check the Unity Console after script recompilation and during playtests for errors; record wave number, alive count over time, and time-to-clear per wave in the validation notes.
- If automated regression coverage is wanted later, it would require adding the Unity Test Framework package and PlayMode tests around the director — explicitly out of scope here (CON-003).

## 7. Rationale & Context

- Clutter is structural, not just cosmetic: queue length grows with wave, spawn interval shrinks with wave, `SpeedScale` rises up to 1.3x, and spawning ignores alive count, while three behaviours stream downward through the same band. Spacing tweaks alone (currently `1.05` in Line/Sine formations) cannot fix overlapping streams.
- Holding invaders on screen (REQ-002) removes vertical streaming overlap and guarantees the player must clear each wave, but holding without spawn gating would pile invaders up indefinitely — hence REQ-001 and REQ-002 must ship together.
- Boss overlap happens because `SpawnCapital()` and `SpawnCarrier()` have no mutual check, their timers are independent (capital: 30s first, then 50-80s; carrier: mid-queue from wave 3), and the HUD already has to arbitrate between them. Deferring rather than dropping preserves boss cadence.
- The mothership reads small partly because the rolled hull's measured bounds are wide but short (`5.00 x 1.77`/`1.98`) and it crosses quickly at the top; any enlargement must update `MothershipHalfExtents` and verify bomb drop offsets, side-exit thresholds (`HalfWidth + 2.4` spawn, `+2.8` despawn, `+3.5` waypoint), and HUD hitbox feel together.
- Rejected for now: removing bottom escape for every behaviour including divers/fleeing/crossers — that would delete designed behaviours (kamikaze, coward bonus, sweep, capital crossing) without evidence the user wants that; Q1 decides the exact exceptions.

## 8. Dependencies & External Integrations

- **EXT-001**: Unity Editor/Player runtime and the existing `SampleScene` composition (`GameManager`, `EnemyWaveDirector`, `MysteryUfo`, `HUD`, `AudioManager` wired in `EnsureRefs()`); no external service integration.
- **EXT-002**: Existing ship prefabs under `Resources/Ships/` loaded via `ShipCatalog` (Ironhold carrier; Meridian/Sovereign motherships) — size changes must be validated against these actual prefabs, falling back to primitive models only when a prefab is missing.
- **EXT-003**: Internal docs `docs/gameplay.md` and `docs/tuning-and-debugging.md` should be updated with the final tuning constants after playtest, so future tuning does not rediscover the wave 3+ clutter cause.

## 9. Examples & Edge Cases

- Wave 3 today: queue = 6 random squads from {Line, Vee, Sine, Dive} with Carrier inserted mid-queue; spawn interval multiplier already shrinks to `1 - 2*0.05 = 0.9`. Target: same queue content, but formations enter only as space frees up.
- Holder precedent: `SpawnHolders()` already places 3 invaders at `HoldY` 1.4-2.1 with `HoldTime` 7-10s, then they resume descending — REQ-002 generalises the hold part, not necessarily the resume part.
- Edge: player idles and kills nothing — held invaders accumulate only up to the REQ-001 gate; the queue head waits instead of flooding the screen, and the wave simply does not finish.
- Edge: shielded invader cycling every 2.0s up / 1.6s down and armored elites at HP 3 must remain killable while holding; no invulnerability may become permanent.
- Edge: carrier holding at `HoldY = 2.3` launches dive minis every 6s while `AliveCount < 14` — minis are Q1 exceptions or must themselves respect the congestion gate.
- Edge: capital timer expiring during wave 1 does nothing until wave 2 (`wave >= 2` check) and defers 5s while the Mystery UFO is active; boss deferral must compose with both rules.
- Edge: `GameOver` sets `Director.Active = false` and clears projectiles; restart calls `ClearAll()` then `StartWave(1)`, which must also reset any new congestion/boss-deferral timers.

## 10. Validation Criteria

- Playtest waves 1-5+ in the Editor with no Console errors after recompilation; record for each wave: time-to-clear, peak `AliveCount`, and whether any in-scope invader escaped off the bottom.
- Wave 3+ screenshot comparison (before/after) shows non-overlapping, individually targetable invaders at peak congestion; player must be able to aim at a chosen invader without another invader covering it.
- Boss scenario passes AC-004/AC-005 for both spawn orders (capital first, carrier first), including deferred spawn after the first boss dies and after it leaves the side-exit threshold.
- Regression pass of AC-006/AC-007 behaviours and AC-008 pause/death/restart edge cases before the change is considered done.
- Final tuning constants are written into code constants and `docs/tuning-and-debugging.md`; any threshold left at its pre-change value must be noted as a deliberate playtest decision.

## 11. Related Specifications / Further Reading

- `docs/gameplay.md` — current gameplay/wave behaviour reference.
- `docs/tuning-and-debugging.md` — tuning constants and debugging notes to update after playtest.
- `docs/architecture.md` — director/`GameManager` composition and partial-class layout.
- Code: `Assets/Scripts/EnemyWaveDirector.cs`, `EnemyWaveDirector.Formations.cs`, `EnemyWaveDirector.Bosses.cs`, `EnemyWaveDirector.Combat.cs`, `Invader.cs`, `ShipCatalog.cs`, `EnemyCatalog.cs`, `GameManager.cs`, `MysteryUfo.cs`.

## Q&A history

Q: Which invaders should stop descending and stay on screen until killed, and which may still dive, flee, or cross off-screen?
A: Regular squads hold until killed; divers, fleeing cowards, carrier minis and the capital crosser keep current dive/flee/cross behaviour (Recommended)

Q: Which boss entities must never be on screen together, and should a blocked boss spawn be deferred until the active one is gone?
A: Capital mothership and Carrier never overlap; defer the later spawn until the first is killed or leaves (Recommended)

Q: Should hold-until-killed apply from wave 1, or only from wave 3 where clutter was reported?
A: From wave 1 — same hold-until-killed rule every wave, sparse early queues keep it gentle (Recommended)

Q: While regular invaders are holding on screen, how should they move and attack?
A: Keep existing horizontal motion (straight/sine), stop only vertical descent at hold rows, and keep attacks to the existing front-bomb drops (Recommended)

Q: Which mothership-class bosses should be enlarged (visual model and hitbox together), given both were described as relatively small?
A: Both capital mothership and carrier (Recommended)

Q: When the Carrier's turn comes while the capital mothership is active, should regular squads keep spawning while the Carrier waits, or pause behind it?
A: Keep spawning regular squads (still subject to the congestion gate) and insert the Carrier later when the capital is gone (Recommended)

Q: Roughly how much larger should both boss hulls feel (visual model and hitbox together, playtest-tuned so the carrier still fits its hold band and the capital still crosses)?
A: Moderately larger — about 20-30% linear scale up for both, tuned in playtest (Recommended)

Q: How should hold rows be laid out for held regular squads, to avoid overlapping clutter?
A: Staggered rows per squad in the upper band — each new squad takes the next free row, forming distinct lines (Recommended)

Q: Should Sweep squads and the existing wave 4+ Hold squads also hold until killed, or keep their current sweep-exit / hold-then-resume-descending behaviours?
A: Keep current behaviours — Sweep squads sweep and exit, Hold squads hold then resume descending; hold-until-killed applies to Descend/Sine/DiveColumn regulars (Recommended)

Q: How should the congestion gate work, and from which wave should it apply?
A: Alive-count cap from wave 3+ only — do not spawn the next squad while AliveCount is at/above a tunable cap (Recommended)

Q: After the wave 3+ alive-count cap drops below its threshold, how should the next squad spawn?
A: Keep the existing spawn timer — the gate only pauses spawning while at/above the cap, then the current randomised interval applies (Recommended)

Q: When every staggered hold row in the upper band is occupied, what should happen to a newly spawning regular squad?
A: Pause regular spawns until a held invader is killed and a row frees (Recommended)

Q: Where in the upper band should the staggered hold rows sit?
A: Upper band near the existing Holder heights (about y 1.4-2.3), rows staggered within/above that range and clear of the capital crossing at y=3.8, playtest-tuned (Recommended)

Q: What should count toward the wave 3+ alive-count cap?
A: All invaders in AliveCount — regulars, bosses, carrier minis, Sweep and Hold squads all count (Recommended)
