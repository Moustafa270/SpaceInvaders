# Architecture

One scene, almost everything built at runtime. No physics engine: manual
integration, manual AABB collisions on the XY plane (see *Collision model*).

- `GameManager` — run state (score/lives/waves), pools, all hit resolution.
- `EnemyWaveDirector` — everything hostile: spawn queues, formations, bosses.
- `PlayerController` — ship, movement, weapons.
- Entities: `Invader`, `Projectile`, `Pickup`, `MysteryUfo`. Passive services
  (`HUD`, `AudioManager`, `Starfield`, FX classes) build visuals in code and
  only listen.

## Scene map

`SampleScene` roots (everything else is created at runtime):

| Root | Role |
|---|---|
| `Main Camera` | Orthographic (size 5), z = −10 looking +Z, post-processing on |
| `Directional Light` / `FillLight_Cool` / `RimLight` | Key / blue fill / magenta rim |
| `Global Volume` | Post stack via `GameVolumeProfile` |
| `Player` | Empty root; `PlayerController` builds the ship in `Awake` (play mode) |
| `EnemyWaveDirector` | Spawn queues, formations, boss scheduling |
| `GameManager` | Run state, pools, collisions, shake |
| `AudioManager` | Pooled SFX sources |
| `HUD` | Canvas root; UI built in code |
| `Background` | `Starfield`: stars + planets |
| `MysteryUfo` | Bonus saucer, hidden until spawned |

Runtime children: invaders under `EnemyWaveDirector`, pools under
`GameManager/Pools`.

## Dependencies

`GameManager` spawns/owns the director, pools projectiles/pickups, resolves
hits, collects pickups, and drives HUD/audio/FX/UFO scheduling. The director
spawns invaders and requests bombs via the manager; bullet hits and deaths go
back through `DamageInvader`/`ExplodeInvader`. `Invader` holds a `ManagerRef`
for movement queries (state, player position, bomb launches, collision
checks). Entities never call spawning APIs directly.

## Classes

| Script | Owns | Key entry points |
|---|---|---|
| `GameManager.cs` (+ `.Pools`/`.Effects`/`.Collisions`) | Run state, pools, **all hit resolution**, shake, pause/restart, UFO scheduling | `StartGame`, `BeginWave`, `HandleProjectile`, `SpawnPickup` |
| `EnemyWaveDirector.cs` (+ `.Formations`/`.Bosses`/`.Combat`) | Wave queues, 7 formations + carrier/capital, front-most bomber pick, drop rolls | `StartWave`, `Spawn*`, `DamageInvader`, `ExplodeInvader`, `IsWaveFinished` |
| `PlayerController.cs` (+ `.Ship`/`.Weapons`) | Rail movement/banking, input, six `Fire*` weapons, death/respawn | `TryFire`, `Die`, `Revive`, `ResetForNewGame` |
| `Invader.cs` (+ `.Model`) | One enemy: model build, behavior machine, health/flash | `Initialize`, `TakeDamage`, `LaunchDiveAt`, `RollModel` |
| `Projectile.cs` (+ `.Models`/`.Emitters`/`.Motion`) | Pooled bullet/bomb: per-style motion in swept substeps, velocity inheritance, attached emitters | `Launch`, `HasHitInvader`, `MarkInvaderHit` |
| `Pickup.cs` | Falling power-up; manager resolves collection | `DropFrom`, `ColorFor(WeaponType)` |
| `MysteryUfo.cs` | Bonus saucer flight + beeps | `Spawn`, `KillByBullet` |
| `HUD.cs` | Entire UI in code (legacy `Text`) | `SetScore/SetLives/SetWeaponDisplay`, `ShowMessage` |
| `AudioManager.cs` | 8-source pool; Kenney pack clips with synthesized fallbacks | `Play*` per event |
| `Starfield.cs` | 3 star layers + 3 planet sprites | `AddStars`, planet wrap |
| `MaterialFactory.cs` | Runtime materials/caching, primitive-part builder, cone mesh | `Emissive`, `Fresnel`, `Part`, `ConePart` |
| `ExplosionEffect.cs` | Pooled layered explosions + voxel debris | `Play`, `PlayHitSparks` |
| `LightningEffect.cs` | Chain-lightning `LineRenderer` with halo/forks | `Strike`, `Regenerate` |
| `FxPuff.cs` | Pooled one-shot emitters (muzzle flashes, trails) | `Build`, `Play`, `Configure` |
| `FxTextures.cs` | Kenney sprite cache (`Resources/FX`), white fallback | `Preload`, `Get` |
| `BeamEffect.cs` | Sustained laser beam (halo + core lines) | `SetBeam`, `Hide` |
| `FloatingText.cs` | Pooled canvas `+points` popups | `Play` |
| `WeaponInfo.cs` | Weapon names/colours + per-level stats | `NameFor`, `ColorFor`, `StatsFor` |
| `EnemyCatalog.cs` | Per-species tint/points/scale/drop behind `EnemyType` | `For(EnemyType)` |
| `ShipCatalog.cs` | Ship prefab ids, cached `Resources` loader, mothership bounds | `Load`, `RandomMothership`, `MothershipHalfExtents` |
| `LootTable.cs` | Drop chances/gift contents (kills + UFO) | `RollDrop`, `RollWeapon` |
| `ObjectPool.cs` | Generic `ObjectPool<T>`: first-available, create-on-overflow | `GetOrCreate`, `FindAvailable` |
| `GameMath.cs` | AABB overlap + degree rotation | `Overlaps`, `RotateDeg` |
| `ShipModelBuilder.cs` | Shared prefab-ship loader for player + invaders | `TryBuild` |

## Lifecycles

- Build work is guarded by `Application.isPlaying`: Edit mode shows bare
  roots (keeps the saved scene clean). **Press Play to see anything** — never
  judge visuals from Edit mode.
- Components find each other via `FindAnyObjectByType` in `Start`/`Awake`
  (no execution-order reliance). `GameManager.EnsureRefs` logs an error if a
  required scene reference is missing rather than creating one at runtime.
- `PlayerController.OnEnable` builds its `InputActionMap` in code and
  `OnDisable` disposes it, so death/revive cycles always rebuild working input.
- Pools (`ObjectPool<T>`): bullets ×32, bombs ×10, explosions ×24, muzzle
  puffs ×8, trail puffs ×32, floating texts ×12, pickups on demand.
  Projectiles/pickups deactivate on recycle; invaders are created/destroyed
  per spawn (infrequent enough not to pool).

## Collision model (no physics bodies)

Deliberate and load-bearing — don't "fix" it with colliders.

- Every entity exposes `HalfExtents` (XY half-size); `GameManager` AABB-tests
  projectile positions each substep.
- Projectiles move in **swept substeps** (≤0.15 u/check) so nothing tunnels
  at low FPS. Pierce projectiles record every invader hit (no repeat damage
  while passing through).
- Player bullet priority in `HandleProjectile`: UFO → invaders → enemy bombs
  → despawn. Enemy bomb: player → ground.
- Enemy↔player and pickup↔player tests run from the moving entity's `Update`.
- `MaterialFactory.Part` destroys primitive colliders at build time so no
  stray physics objects exist.

## Coordinates

- Gameplay on the XY plane at z ≈ 0. Camera (half-height 5) at z = −10;
  `HalfWidth = 5 × aspect`, computed live (landscape assumed).
- Depth dressing at positive Z (stars z 3–12, planets z 9–11.5). Lightning
  forced to z = −0.6 to overlay ships; bullet spawn offset −0.1 z.
- Down-screen is −Y: player at `PlayerStartY = −3.9`, impacts resolve at
  `GroundY = −4.62`.

## Configuration assets

| Asset | Role |
|---|---|
| `Assets/Settings/PC_RPAsset.asset` | Desktop URP (HDR grading, tuned shadows) |
| `Assets/Settings/GameVolumeProfile.asset` | ACES + bloom + vignette + grain |
| `Assets/Settings/SpaceSky.mat` | Dark sky for ambient/reflections |
| `ProjectSettings/EditorSettings.asset` | Enter Play Mode: **domain reload disabled** (see debugging doc) |

`SampleSceneProfile.asset` is the PC RP asset's default volume profile;
`DefaultVolumeProfile.asset` is referenced by URP global settings.
