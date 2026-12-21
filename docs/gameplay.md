# Gameplay

## Run flow

- **Ready → Playing** (`StartGame` or `R`). Pause toggles `timeScale` (Esc/P).
- **No inter-wave pause:** queue empty + no invaders alive → next wave starts
  the same frame; the "WAVE N" banner is cosmetic (1.4s). Leftover
  projectiles/UFO cleared at that moment.
- **Death:** −1 life, weapon kept, shot level → 1, respawn at centre after
  1.5s with 2s invulnerability blink.
- **Game over** at 0 lives (`R` restarts). No victory — waves are endless.
  High score in `PlayerPrefs` (`SpaceInvadersHighScore`); one extra life per
  run at 1500 pts (`ExtraLifeAt`).

## Waves

`EnemyWaveDirector.StartWave(n)` queues squads spawned above the screen every
`Random(1.6, 3.2) × max(0.6, 1 − 0.05·(n−1))` s (first after 0.8s). A wave ends
when the queue is empty and no invaders are alive; enemies exiting the bottom
count as cleared (no penalty).

- Wave 1 scripted: Line, Vee, Line.
- Wave 2+: `min(3 + wave, 8)` squads from the unlocked pool (no immediate
  repeats): Line+Vee always; Sine from w2; Dive from w3; Sweep+Hold from w4.
- Carrier inserted once at queue midpoint from wave 3. Capital ship on its
  own timer (~30s into a run, then every 50–80s, wave 2+; suppressed while
  the UFO is active).
- Speed: base × `SpeedScale = min(1.3, 1 + 0.035·(wave−1))`, × `DescentSpeedFactor = 0.7`
  for descending patterns (divers/capital exempt).

## Formations, archetypes, bosses

Points by type: squid-elite 30, crab 20, octopus 10, carrier 300, capital 500.
Ship model is chosen per formation (see [rendering-and-assets.md](rendering-and-assets.md)).

| Formation | Behavior | Pattern | Ship |
|---|---|---|---|
| Line | `Descend` | 5–7 in a row, centre elite | Azurite (+Kestrel centre) |
| Vee | `Sine` small amp | Leader low, wings trailing up-back | Kestrel / Azurite |
| Sine swarm | `Sine` amp 1.4 | Row ripples sideways while descending | Starling |
| Dive column | `DiveColumn` → `Diver` | File; bottom ship snapshots player x at y 2.2 and kamikazes (9 u/s², cap 7) | Lancer (+Hornet) |
| Corner sweepers | `Waypoint` | Enter from a top corner, exit bottom | Nightjar |
| Holders | `Holder` | Hold band, strafe shooting, resume after 7–10s | Sentry sides, Bulwark centre |
| Carrier (w3+, 1/wave) | `Holder` + spawner | Holds y 2.3 for 14s, launches 2 divers every 6s (cap 14), HP `12+2/wave` (cap 24) | Ironhold |
| Capital (w2+) | `Waypoint` | Crosses top at y 3.8; 3-way bomb spread + smoke below half HP, HP `36+2/wave` (cap 60) | Meridian / Sovereign |

Enemy bombs come from front-most candidates (no ally within 0.55 u below in
x) every `max(0.45, 1.15 − 0.12·(wave−1))` s ± random; divers/holders/cowards
excluded (holders shoot on their own timer).

**Archetypes** (layered over type/ship):

- **ArmoredElite** (Line centre, Vee leader, Holder centre odd waves): HP 3
  (2 on w1); each hit cracks a stage — debris, hitbox ×0.92, speed ×1.15.
- **Shielded** (25% of Sine from w4; Holder centre even waves): bubble 2.0s
  up / 1.6s down; while up, bullets are consumed (clang + sparks), Lightning
  chains through for 0.
- **Coward** (dive tail from w3, HP 2): first non-lethal hit → flees to a top
  corner and escapes (counts cleared); killing it fleeing pays +20.
- **Bosses:** carrier/capital show a HUD boss bar; multi-HP enemies smoke
  below max HP.

**Mystery UFO** (bonus crosser, every 18–28s when ≤50 invaders alive): 1 HP,
50/100/150/200/300 pts, beeps while active, crosses at y 4.42, guaranteed
gift on kill (75% weapon / 25% life).

## Weapons

One at a time; unified shot level 1–5 scales each differently. Death keeps
type, resets level to 1. Maxed same-type pickup → +200 pts. Names/colours/
stats: `WeaponInfo`. Projectile weapons are gated by the 15 active-bullet cap;
hitscan weapons (Lightning, Laser) bypass it.

| Weapon | Pattern | Cooldown | Level scaling |
|---|---|---|---|
| Blaster (starter) | Fan from separated emitters, ±5–20° by level, slight drag, ~10% strafe inherited | 0.28s | 1→5 bullets |
| Machine Gun | Parallel streams from alternating emitters, ±0.6° spread | 0.13→0.07s | 1→3 streams |
| Lightning Gun | Hitscan chain: nearest enemy within 12u, chains within 3.2u | 0.55→0.34s (fizzle 0.15s) | Chains lvl+1 targets; damage lvl+1 decaying 1/hop (min 1) |
| Neutron Lance | Piercing orb (speed 16, wobble/drag/trail), slow ×0.55 for 1.25s | 0.30s | Pierces `level` invaders |
| Missiles | Homing (lead pursuit, turn 2.2→4.5 rad/s), dmg 2, splash 1.25u/1 | 0.60s (1) / 0.75s (2) | Twin launch lvl 3–5 |
| Laser | Hold-to-fire continuous piercing beam, no heat | per-frame tick | 7 DPS to every invader in the column |

Projectiles are pooled with per-launch style/damage/pierce/slow; motion is
integrated per style in swept substeps and shots inherit part of the
shooter's velocity. Enemy bombs (plasma eggs) inherit ~85% of the firer's
velocity, start at 62% of terminal speed (5.2–7.5 u/s by wave), and
accelerate under gravity + quadratic drag. Firing kicks the player model.

## Pickups

- **Drop roll** on bullet kills (`ExplodeInvader`; kamikaze deaths never
  drop): carrier/capital always drop, others 20% (`PickupDropChance`).
  75% (`WeaponDropShare`) weapon (random of the 5 non-starter weapons), else Life.
- Falls at 2.2 u/s with sway/spin; collected by AABB overlap (works while
  invulnerable).
- Effects: Life → +1 life. Same weapon → +1 level (+200 at cap). Different
  weapon → switch, level preserved.

## Input

Code-built `InputActionMap` (`PlayerController.OnEnable`, disposed in
`OnDisable` — rebuilds cleanly across death/revive). No `.inputactions`
asset; don't add one without removing the code map.

- Move: WASD/arrows/gamepad stick composites; x only (rail, clamped to
  `±(HalfWidth − 0.65)`), banking from input.
- Fire: Space / gamepad South / mouse. Semi-auto on press; Laser hold-to-fire.
- Pause (Esc/P) and restart (R) read from `Keyboard.current` in `GameManager.Update`.

## HUD

All in code (`HUD.cs`, legacy `Text`): score, hi-score, wave, lives, weapon
readout (`NAME ×level`, colour-coded), boss HP bar (active boss only),
controls hint, centre banners. Kills spawn floating `+points` popups.

## Scoring

Squid-elite 30 · crab 20 · octopus 10 · carrier 300 · capital 500 ·
fleeing-coward bonus +20 · UFO {50,100,150,200,300} · capped pickup +200 ·
extra life once per run at 1500.
