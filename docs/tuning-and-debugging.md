# Tuning and Debugging

Every gameplay-affecting constant in one place, plus the operational
pitfalls this codebase has actually hit — read the pitfalls section before
debugging anything that "makes no sense".

## Tuning registry

Values verified against the code at time of writing. "Where" gives the
owning class; search that name to find the constant.

### Waves and spawning (`EnemyWaveDirector`)

| Knob | Value | Effect |
|---|---|---|
| `SpeedScale` | `min(1.3, 1 + 0.035·(wave−1))` | Per-wave speed multiplier for *all* spawns |
| `DescentSpeedFactor` | 0.7 | Extra descent slowdown; exempt: `Diver` behavior and capital (type 4) |
| First spawn delay | 0.8s (`spawnTimer` in `StartWave`) | Breathing room at wave start |
| Squad gap | `Random(1.6, 3.2) × max(0.6, 1 − 0.05·(wave−1))` s | Time between formations |
| Base descent speeds | Line 1.15 · Vee 1.25 · Sine 1.05 · Dive 1.35 · Sweep 1.7 · Holder 1.45 · Carrier 1.05 · Capital 0.75 (horizontal) | Before scale × factor |
| Bomb interval | `max(0.45, 1.15 − 0.12·(wave−1))` s × `Random(0.7, 1.5)` | Global front-most shooter cadence (`GameManager.BombInterval`) |
| Bomb speed | `min(7.5, 5.2 + 0.25·(wave−1))` | Vertical bomb velocity (`GameManager.EnemyBombSpeed`) |
| Holder behavior | hold 7–10s at band y 1.4–2.1, own shot timer 1.5–2.2s | `SpawnHolders` |
| Carrier | HP `min(24, 12 + 2·(wave−1))`, hold 14s at y 2.3, mini every 6s (first at 4s), alive cap 14 | `SpawnCarrier` |
| Capital | HP `min(60, 36 + 2·wave)`, crossing speed 0.75×scale, bomb timer 1.6–2.4s, first at 30s then every 50–80s (wave 2+) | `SpawnCapital`; suppressed while UFO active (retry 5s) |
| Pickup drop | `PickupDropChance = 0.20`, `WeaponDropShare = 0.75`; carrier + capital guaranteed | `ExplodeInvader` |

### Player and weapons (`PlayerController`, `GameManager`)

| Knob | Value | Effect |
|---|---|---|
| Move speed | 8 u/s | Rail movement |
| Bullet speed | 13 (`PlayerBulletSpeed`), Pulse +2, Pierce 16, Heavy 10 | Projectile velocity |
| Active bullet cap | 15 | Gates `TryFire` for *all* weapons (incl. Lightning) |
| Blaster cooldown | 0.28s | Fan angles per level in `FanAngles` |
| Pulse cooldown | `max(0.07, 0.13 − 0.012·(lvl−1))` s | Streams per level: 1/2/2/3/3 |
| Lightning | chain ≤ lvl+1 targets, damage lvl+1 decaying 1/hop, chain radius 3.2u, primary range 12u, cooldown `max(0.34, 0.55 − 0.04·(lvl−1))`, fizzle 0.15s | `FireLightning` |
| Pierce | cooldown 0.3s, pierce count = level | `FirePierce` |
| Death | level → 1 (weapon kept), respawn 1.5s, invulnerable 2s | `Die` / `RespawnRoutine` |
| Extra life | 1500 pts, once per run (`ExtraLifeAt`) | `AddScore` |
| Camera shake | trauma decay 1.4/s (unscaled), offset ≤0.18u | `GameManager.Update` |

### Presentation

| Knob | Value | Where |
|---|---|---|
| Star layers | far 70 @ 0.45–0.65 · mid 70 @ 1.1–1.7 · near 45 @ 2.4–3.4 u/s | `Starfield.AddStars` |
| Planet drift | 0.45 / 0.65 / 0.35 u/s by depth plane | `Starfield` planet entries |
| Scroll scale | `min(1.6, 1 + 0.08·(wave−1))` | `GameManager.ScrollSpeedFactor` |
| Bloom | threshold 1.1, intensity 0.7, scatter 0.7 | `GameVolumeProfile` |
| Key/fill/rim lights | 2.6 warm / 120 blue point / 1.3 magenta directional | Scene lights (see rendering doc) |
| Fresnel rim | power 1.8 (broad) via factory default, intensity 1.2 | `MaterialFactory.Fresnel` |

## Debugging playbook

### "The scene is empty in Edit mode"

By design. `PlayerController`, `Invader`, `HUD`, `Starfield`, `AudioManager`
all guard model/UI building with `Application.isPlaying`; the saved scene
contains only roots. Press Play — everything materializes then. This also
means **never judge visuals from Edit mode screenshots**.

### "Everything renders flat cyan"

Two known causes, both transient:

1. **First-render shader compilation** (first second or so of a play
   session, or right after adding a material): URP shows a flat cyan
   placeholder until variants finish compiling. Wait, re-screenshot.
2. **Destroyed cached materials**: Enter Play Mode has domain reload
   *disabled* (`ProjectSettings/EditorSettings.asset`,
   `m_EnterPlayModeOptions: 1`), so static caches survive play sessions
   holding destroyed Unity objects. `MaterialFactory` and the ship-prefab
   cache validate with Unity's null check and evict — if you add a new
   static cache of Unity objects, do the same, or second play sessions
   will render with dead assets.

### "The game freezes when X spawns"

First-render and first-load hitches are synchronous: `Resources.Load` +
mesh/texture upload + shader compilation all happen on the main thread.
The capital ship originally froze every spawn because nothing cached its
prefab/materials and the editor unloaded them between appearances. Fix
pattern (now applied): preload in `Awake`, warm up renders during the wave
intro, cache loaded prefabs in a static dictionary. If a freeze persists
past the *first* spawn of a session, capture `Editor.log` timestamps —
a repeating hitch is a load problem; a true "Reloading Domain" dialog
mid-play means assemblies recompiled (check for files changing on disk
during play, e.g. an agent or editor process touching `Assets/`).

### "Screenshots don't match realtime"

Three compounding effects, all observed repeatedly:

- **Async capture lag:** `manage_camera screenshot` in the editor captures
  a later frame than requested — HUD/score in the image may be seconds
  ahead of your probe data.
- **Unfocused dilation:** when the editor Game view isn't focused, game
  time runs slower than wall time (frame-rate throttling + delta clamping).
  Timers measured in wall-clock will look ~3–5× longer. Focus the Game
  view for realtime pacing.
- **Editor pause ≠ game pause:** the toolbar Pause button freezes
  `Time.deltaTime` to 0 with no HUD indication (positions freeze exactly,
  unlike the Esc pause which shows "PAUSED"). If entities are frozen but
  the game isn't showing PAUSED, check the editor state
  (`is_paused`) first.

### Probing live state without touching the project

- Hierarchy reads (`parent = EnemyWaveDirector`, transforms on) give live
  invader names/positions — the reliable way to confirm spawns, movement
  rates (diff two probes), and despawn behavior.
- Console filtered by `Assets` keeps script/shader errors readable.
- Beware: *re-entering* Play after a compile reloads the domain and resets
  the run — a "restart" you didn't intend during timed tests.

### Common configuration traps

- **Fresh clone renders primitive ships:** expected — the FBX ships live in
  gitignored packs. The game falls back by design; don't chase missing
  meshes as a bug without checking `.gitignore`.
- **No `.inputactions` asset.** The template's `InputSystem_Actions` was
  unused (actions are built in code, `PlayerController.OnEnable`) and was
  removed in cleanup, along with its ProjectSettings references.
- **Magenta objects:** a Built-in Standard material in this URP project
  (check the material's shader if anything renders pink).
- **Scene YAML conflicts:** `.unity`/`.prefab` files merge badly. Serialize
  work in one editor, commit the scene every feature, and resolve conflicts
  by taking one side + rebuilding the delta, not by hand-merging YAML.
