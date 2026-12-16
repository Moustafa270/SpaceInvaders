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
| Carrier (wave 3+, 1/wave) | `Holder` + spawner | Holds at y 2.3 for 14s, launches 2 divers from its hatch every 6s (cap 14 alive), HP 12+2/wave (cap 24) | Dropship R35 prefab (primitive fallback) |
| Capital ship (wave 2+) | `Waypoint` across the top | Slow side-to-side crossing at y 3.8, bomb spreads (3-way below half HP), smoke below half HP, HP 36+2/wave (cap 60) | F3 Corvette, random colour |

Enemy shooting is from the front-most invader candidates (no ally directly
below within 0.55 units in x), on `BombInterval =
max(0.45, 1.15 − 0.12·(wave−1))` seconds, randomized per shot. Divers and
holders are excluded from that pick (holders shoot on their own timer).

The **Mystery UFO** is a separate bonus crosser (manager-scheduled every
18–28s when ≤50 invaders are alive): 1 HP, worth a random 50/100/150/200/300,
warbling beeps while active, crosses at the very top (y 4.42).

## Weapons

One weapon at a time; a **unified shot level 1–5** scales each weapon
differently. Death keeps the weapon type, resets level to 1. A maxed-out
weapon pickup of the *current* type converts to +200 points.

| Weapon | Pattern | Cooldown | Level scaling |
|---|---|---|---|
| **Blaster** (starter) | Centre-spawn fan volley (±7°/±12°/±5°,±16°/±10°,±20° by level) | 0.28s | Bullet count 1→5 |
| **Pulse** | Parallel streams (offsets ±0.18, then ±0.24 + centre) | 0.13s → 0.07s | Stream count 1→3, shrinking cooldown |
| **Lightning** | Hitscan chain-zap (no projectile): nearest enemy within 12u of the nose, chains to nearest unstruck within 3.2u of the previous target | 0.55s → 0.34s (fizzle 0.15s) | Chain length = level+1 targets; damage starts at level+1, decays 1 per hop (min 1) |
| **Pierce** | Thin lance, speed 16 | 0.30s | Passes through `level` invaders |

Firing is gated by the active-bullet cap (15) even for Lightning (it spawns
no projectiles, but the gate in `TryFire` still applies — a known quirk: at
15 bullets in flight Lightning also can't fire).

Bullets are pooled projectiles with per-launch `Damage`, `PierceRemaining`,
model scale, and hitbox scale. No homing weapon exists. Enemy bombs are pooled
vertical projectiles (capital spreads reuse the angled general launch).

## Pickups

- **Drop roll** on any bullet kill (`ExplodeInvader` with points awarded):
  carrier and capital always drop; others roll `PickupDropChance = 20%`.
  Of drops, `WeaponDropShare = 75%` are weapons (random of Pulse/Lightning/
  Pierce), the rest are Life. Collision deaths (kamikaze) never drop.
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
- **Fire:** Space / gamepad South / mouse left button.
- **Pause/Restart** are read directly from `Keyboard.current` in
  `GameManager.Update` (Esc/P pause, R restart in any state).

The `Assets/InputSystem_Actions.inputactions` asset from the project
template is **not used by any code** — it's a leftover. Don't wire it up
without removing the code-built map first.

## HUD

Built entirely in code (`HUD.cs`, legacy UI `Text`, dynamic OS font):
score (top-left), hi-score (top-centre), wave (top-right), lives
(bottom-left), weapon readout `NAME ×level` colour-coded per weapon
(bottom-right), controls hint (bottom-centre), and centre banner messages
(waves, pause, game over). `CanvasScaler` references 1920×1080.

## Scoring reference

Squid-elite 30 · crab 20 · octopus 10 · carrier 300 · capital 500 ·
UFO random {50, 100, 150, 200, 300} · capped weapon pickup conversion +200 ·
extra life (once per run) at 1500.
