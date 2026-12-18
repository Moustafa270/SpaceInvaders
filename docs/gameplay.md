# Gameplay

Everything the player experiences, mechanically: run flow, waves, enemies,
weapons, pickups, scoring, input, and HUD.

## Run flow

```mermaid
stateDiagram-v2
    [*] --> Ready
    Ready --> Playing: StartGame / R
    Playing --> Playing: wave finished -> BeginWave (instant, banner cosmetic)
    Playing --> Playing: player dies, lives remain -> respawn after 1.5s
    Playing --> GameOver: lives exhausted
    GameOver --> Playing: R (restart)
    Playing --> Playing: Esc/P pause toggle (timeScale 0)
```

Key properties of the flow:

- **No inter-wave pause.** When the queue is empty and no invaders remain,
  `GameManager` increments the wave and calls `BeginWave` in the same frame.
  The "WAVE N" banner is cosmetic (fades after 1.4s, generation-guarded).
  Leftover projectiles and the UFO are cleared at the clear moment.
- **Death** costs a life, resets shot level to 1 (weapon type is kept), and
  respawns the ship at centre after 1.5s with a 2s invulnerability blink.
  Death during a wave transition is impossible (transition is instant), but
  death *while* the respawn timer runs is handled by `ResetForNewGame`
  stopping the player's coroutines — see the replay-freeze post-mortem in
  [tuning-and-debugging.md](tuning-and-debugging.md).
- **Game over** when lives run out. There is no victory state — waves are
  endless and escalate. High score persists in `PlayerPrefs`
  (`SpaceInvadersHighScore`); an extra life is awarded once per run at
  1500 points (`ExtraLifeAt`).

## Waves and the director

`EnemyWaveDirector.StartWave(n)` builds a spawn queue; squads spawn above
the screen (y ≈ top + 0.9…2.4 depending on pattern) every
`Random(1.6, 3.2)s × max(0.6, 1 − 0.05·(n−1))`, first after 0.8s. A wave
finishes when the queue is empty **and** no invaders are alive — enemies
that fly off the bottom count as cleared (no penalty, by design).

Queue composition:

- **Wave 1** is scripted: Line, Vee, Line.
- **Wave 2+:** `min(3 + wave, 8)` squads drawn from the unlocked pool
  (no immediate repeats): Line + Vee always; Sine from wave 2; Dive from
  wave 3; Sweep + Hold from wave 4.
- **Carrier** (Dropship) is inserted once at the queue midpoint from wave 3.
- **Capital ship** runs on its own timer (first ~30s of a run, then every
  50–80s, wave 2+; suppressed while the UFO is active).

Speed scaling: every spawn's base speed is multiplied by
`SpeedScale = min(1.3, 1 + 0.035·(wave−1))` and, for descending patterns, by
`DescentSpeedFactor = 0.7`. Kamikaze divers and the capital ship are exempt
from the 0.7 factor. Effective wave-1 descent speeds: Line 0.81, Sine 0.74,
Vee 0.88, Dive 0.95, Sweep 1.19, Holder 1.02, Carrier 0.74 u/s.

## Formations and enemy behaviors

`Invader` carries a behavior state machine (`EnemyBehavior`). Points and
explosion tint are by **type index** (0 squid-elite 30, 1 crab 20, 2 octopus
10, 3 carrier 300, 4 capital 500); the visual ship is chosen per formation
(see rendering doc for the model pipeline).

| Formation | Behavior | Pattern | Ship model |
|---|---|---|---|
| Line | `Descend` | 5–7 in a row, centre ship is elite type | Azurite (+Kestrel centre) |
| Vee | `Sine` (small amp, shared phase) | Leader low, 2 wings trailing up-back | Kestrel leader, Azurite wings |
| Sine swarm | `Sine` (amp 1.4, phase-offset per ship) | Row rippling sideways as it descends | Starling |
| Dive column | `DiveColumn` → `Diver` | Vertical file; bottom ship snapshots your x at trigger height (y 2.2) and kamikazes (accelerates 9 u/s², cap 7) | Lancer (+Hornet tail) |
| Corner sweepers | `Waypoint` | Enter diagonally from a top corner, straighten, exit bottom | Nightjar |
| Holders | `Holder` | Descend to a hold band, strafe (sin) shooting on a short timer, resume after 7–10s | Sentry sides, Bulwark centre (elite) |
| Carrier (wave 3+, 1/wave) | `Holder` + spawner | Holds at y 2.3 for 14s, launches 2 divers from its hatch every 6s (cap 14 alive), HP 12+2/wave (cap 24) | Ironhold (Jackpot capital, bounds-fit 1.52×3.75, primitive fallback) |
| Capital ship (wave 2+) | `Waypoint` across the top | Slow side-to-side crossing at y 3.8, bomb spreads (3-way below half HP), smoke below half HP, HP 36+2/wave (cap 60) | Meridian or Sovereign (random per appearance, bounds-fit 5.0 long) |

Enemy shooting is from the front-most invader candidates (no ally directly
below within 0.55 units in x), on `BombInterval =
max(0.45, 1.15 − 0.12·(wave−1))` seconds, randomized per shot. Divers, holders,
and fleeing cowards are excluded from that pick (holders shoot on their own
timer).

**Archetypes** (`EnemyArchetype`, layered over type index/ship — Chicken
Invaders-style personalities without chickens):

- **ArmoredElite** (Line centre, Vee leader, Holder centre on odd waves):
  HP 3 (2 on wave 1). Each surviving hit cracks a stage: debris burst,
  hitbox ×0.92, speed ×1.15.
- **Shielded** (25% of Sine ships from wave 4; Holder centre on even waves):
  bubble cycle 2.0s up / 1.6s down. While up, bullets are consumed with clang
  + sparks and deal no damage; Lightning chains through dealing 0.
- **Coward** (Dive-column tail from wave 3, HP 2): first non-lethal hit makes
  it flee up to a top corner and escape (counts as cleared). Killing it while
  fleeing pays +20 bonus.
- **MotherCarrier / Mothership:** carrier/capital bosses; HUD boss bar shows
  the active boss. Multi-HP enemies smoke when damaged (below max HP).

The **Mystery UFO** ("Gift Saucer") is a separate bonus crosser
(manager-scheduled every 18–28s when ≤50 invaders are alive): 1 HP, worth a
random 50/100/150/200/300, warbling beeps while active, crosses at the very
top (y 4.42), and drops a guaranteed gift (75% weapon / 25% life) on kill.

## Weapons

One weapon at a time; a **unified shot level 1–5** scales each weapon
differently. Death keeps the weapon type, resets level to 1. A maxed-out
weapon pickup of the *current* type converts to +200 points.

| Weapon | Pattern | Cooldown | Level scaling |
|---|---|---|---|
| **Blaster** (starter) | Fan volley from separated emitters (centre nose, wings for side streams); ±7°/±12°/±5°,±16°/±10°,±20° by level, ±0.25° jitter, ±1.5% speed variance, slight drag, ~10% of ship strafe velocity inherited, rolling tracer streaks | 0.28s | Bullet count 1→5 |
| **Machine Gun** | Parallel pea streams from alternating emitters (offsets ±0.18, then ±0.24 + centre), ±0.6° spread, ±3% speed variance, ~8% strafe inheritance | 0.13s → 0.07s | Stream count 1→3, shrinking cooldown |
| **Lightning Gun** | Hitscan chain-zap (no projectile): nearest enemy within 12u of the nose, chains to nearest unstruck within 3.2u of the previous target | 0.55s → 0.34s (fizzle 0.15s) | Chain length = level+1 targets; damage starts at level+1, decays 1 per hop (min 1) |
| **Neutron Lance** | Piercing plasma orb, speed 16, slight drag, decaying lateral wobble, distance-spaced drifting trail; applies slow (×0.55 speed, 1.25s) on hit | 0.30s | Passes through `level` invaders |
| **Missiles** | Soft launch ~5.5 u/s thrusting to ~13 cruise, homing with lead pursuit and ramping turn rate (2.2→4.5 rad/s, retargets on death), attached tail exhaust/smoke particles, damage 2, splash 1.25u/1 dmg | 0.60s (1) / 0.75s (2) | 1 missile lvl 1–2, twin launch lvl 3–5 |
| **Laser** | Hold-to-fire continuous piercing beam (no projectile, no heat) | — (per-frame tick) | 7 DPS to every invader in the beam column; damage banked per target |

Hitscan weapons (Lightning Gun, Laser) bypass the active-bullet cap (15);
projectile weapons are gated by it.

Bullets are pooled projectiles with per-launch `Style` (Bullet/Pea/Orb/
Missile/EggBomb models), `Damage`, `PierceRemaining`, slow fields, model
scale, and hitbox scale. Motion is integrated per style inside the swept
substeps (gravity/drag/thrust/wobble profiles in `Projectile`), and shots
inherit a fraction of the shooter's velocity. Enemy bombs are pooled
plasma eggs: they inherit ~85% of the firing ship's velocity, start at 62%
of the wave terminal speed, and accelerate under gravity + quadratic drag
toward that terminal speed (5.2–7.5 u/s by wave), tumbling with a smoke
trail. Firing also kicks the player model (recoil). Weapon names/colours
live in one table (`WeaponInfo` in `WeaponDefinition.cs`).

## Pickups

- **Drop roll** on any bullet kill (`ExplodeInvader` with points awarded):
  carrier and capital always drop; others roll `PickupDropChance = 20%`.
  Of drops, `WeaponDropShare = 75%` are weapons (random of Machine Gun /
  Lightning Gun / Neutron Lance / Missiles / Laser), the rest are Life.
  Collision deaths (kamikaze) never drop. The shard roll lives in
  `GameManager.RollGiftDrop`, shared with the UFO's guaranteed gift.
- **Behavior:** falls at 2.2 u/s with sinusoidal sway (±0.4) and spin/pulse;
  despawns below the screen. Collected by AABB overlap with the player
  (even while invulnerable from respawn blink).
- **Effects:** Life → +1 life. Weapon same-type → +1 level (or +200 at cap).
  Weapon different type → switch weapon, unified level preserved.
- **Death rule:** shot level resets to 1, weapon type retained.

## Input

Actions are constructed in code (`PlayerController.OnEnable`, an
`InputActionMap` disposed in `OnDisable` — so death/deactivation cycles
rebuild them cleanly):

- **Move:** `Vector2` composites on WASD and arrow keys, plus gamepad
  left stick; only the x component is used (rail movement, clamped to
  `±(HalfWidth − 0.65)`), with banking tilt derived from input.
- **Fire:** Space / gamepad South / mouse left button. Semi-automatic weapons
  fire on press; the **Laser is hold-to-fire** (beam + hum while held).
- **Pause/Restart** are read directly from `Keyboard.current` in
  `GameManager.Update` (Esc/P pause, R restart in any state).

Input actions are built in code (`PlayerController.OnEnable`); the project
template's `InputSystem_Actions.inputactions` asset was unused and has been
removed. Don't re-add an action asset without removing the code-built map first.

## HUD

Built entirely in code (`HUD.cs`, legacy UI `Text`, dynamic OS font):
score (top-left), hi-score (top-centre), wave (top-right), lives
(bottom-left), weapon readout `NAME ×level` colour-coded per weapon
(bottom-right), boss HP bar with name (top-centre, only while a boss is
active), controls hint (bottom-centre), and centre banner messages
(waves, pause, game over). `CanvasScaler` references 1920×1080. Kills also
spawn floating `+points` world-space popups (`FloatingText` pool).

## Scoring reference

Squid-elite 30 · crab 20 · octopus 10 · carrier 300 · capital 500 ·
coward fleeing bonus +20 · UFO random {50, 100, 150, 200, 300} ·
capped weapon pickup conversion +200 · extra life (once per run) at 1500.
