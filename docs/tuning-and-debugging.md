# Tuning and Debugging

## Tuning registry

Values verified against the code. "Where" = owning class to search.

### Waves/spawning (`EnemyWaveDirector`, `GameManager`)

| Knob | Value | Effect |
|---|---|---|
| `SpeedScale` | `min(1.3, 1 + 0.035·(wave−1))` | Speed multiplier, all spawns |
| `DescentSpeedFactor` | 0.7 | Descent slowdown; exempt: divers, capital |
| First spawn delay | 0.8s | Wave-start breathing room |
| Squad gap | `Random(1.6, 3.2) × max(0.6, 1 − 0.05·(wave−1))` s | Between formations |
| Base speeds | Line 1.15 · Vee 1.25 · Sine 1.05 · Dive 1.35 · Sweep 1.7 · Holder 1.45 · Carrier 1.05 · Capital 0.75 | Before scale × factor |
| Bomb interval | `max(0.45, 1.15 − 0.12·(wave−1))` s × `Random(0.7, 1.5)` | Front-most shooter cadence |
| Bomb speed | `min(7.5, 5.2 + 0.25·(wave−1))` | Vertical bomb velocity |
| Holders | Hold 7–10s at y 1.4–2.1, own shot timer 1.5–2.2s | `SpawnHolders` |
| Carrier | HP `min(24, 12 + 2·(wave−1))`, hold 14s at y 2.3, minis every 6s (cap 14) | `SpawnCarrier` |
| Capital | HP `min(60, 36 + 2·wave)`, speed 0.75×scale, bombs 1.6–2.4s, first 30s then 50–80s (w2+; suppressed while UFO active) | `SpawnCapital` |
| Pickup drop | `PickupDropChance = 0.20`, `WeaponDropShare = 0.75`; carrier/capital guaranteed | `ExplodeInvader` |

### Player/weapons (`PlayerController`, `GameManager`)

| Knob | Value | Effect |
|---|---|---|
| Move speed | 8 u/s | Rail movement |
| Bullet speed | 13 (`PlayerBulletSpeed`), Machine Gun +2, Pierce 16 | Projectile velocity |
| Active bullet cap | 15 | Gates `TryFire` (Lightning included) |
| Blaster cooldown | 0.28s | Fan angles per level in `FanAngles` |
| Machine Gun cooldown | `max(0.07, 0.13 − 0.012·(lvl−1))` s | Streams per level: 1/2/2/3/3 |
| Lightning | Chain ≤ lvl+1 targets, damage lvl+1 decaying 1/hop, chain radius 3.2u, range 12u, cooldown `max(0.34, 0.55 − 0.04·(lvl−1))`, fizzle 0.15s | `FireLightning` |
| Pierce | Cooldown 0.3s, pierce count = level | `FirePierce` |
| Death | Level → 1 (weapon kept), respawn 1.5s, invulnerable 2s | `Die` / `RespawnRoutine` |
| Extra life | 1500 pts, once per run (`ExtraLifeAt`) | `AddScore` |
| Camera shake | Trauma decay 1.4/s (unscaled), offset ≤0.18u | `GameManager.Update` |

### Presentation

| Knob | Value | Where |
|---|---|---|
| Star layers | Far 70 @ 0.45–0.65 · mid 70 @ 1.1–1.7 · near 45 @ 2.4–3.4 u/s | `Starfield.AddStars` |
| Planet drift | 0.45 / 0.65 / 0.35 u/s by depth plane | `Starfield` |
| Scroll scale | `min(1.6, 1 + 0.08·(wave−1))` | `GameManager.ScrollSpeedFactor` |
| Bloom | Threshold 1.1, intensity 0.7, scatter 0.7 | `GameVolumeProfile` |
| Lights | Key 2.6 warm / fill 120 blue / rim 1.3 magenta | Scene (rendering doc) |
| Fresnel rim | Power 1.8 (factory default), intensity 1.2 | `MaterialFactory.Fresnel` |

## Debugging pitfalls

- **Empty scene in Edit mode:** by design — everything guards on
  `Application.isPlaying`; only roots are saved. Press Play; never judge
  visuals from Edit mode.
- **Flat cyan rendering:** (1) first-render shader compilation — wait and
  re-screenshot; (2) destroyed objects in static caches — domain reload is
  disabled (`m_EnterPlayModeOptions: 1`), so new static caches of Unity
  objects must null-validate and evict like `MaterialFactory`/`ShipCatalog`,
  or the second play session renders dead assets.
- **Freeze on spawn:** first `Resources.Load` + upload + shader compile is
  synchronous. Preload in `Awake`, warm up during wave intro, cache prefabs
  statically. A hitch only on first spawn is normal; a mid-play "Reloading
  Domain" means something recompiled (check for files changing under
  `Assets/` during play).
- **Screenshots ≠ realtime:** editor capture lags a frame; an unfocused Game
  view dilates game time ~3–5× vs wall clock; toolbar Pause freezes
  `Time.deltaTime` with no "PAUSED" HUD (check `is_paused` before debugging
  frozen entities). Focus the Game view for timed tests.
- **Probing:** hierarchy reads (parent = `EnemyWaveDirector`, transforms on)
  give live names/positions; console filtered by `Assets` for errors. Note
  re-entering Play after a compile reloads the domain and resets the run.
- **Config traps:** fresh clones show primitive ships (gitignored packs —
  check `.gitignore` before calling it a bug); there is deliberately no
  `.inputactions` asset (input built in code); magenta = Built-in Standard
  material in this URP project; `.unity`/`.prefab` YAML merges badly —
  serialize in one editor, commit the scene every feature, resolve by taking
  one side and rebuilding the delta.
