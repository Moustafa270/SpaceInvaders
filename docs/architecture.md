# Architecture

How the code is organised, who talks to whom, and the invariants that make
the whole thing work. Read this first if you're new to the codebase.

## The one-paragraph version

There is exactly one scene and almost everything in it is built at runtime.
`GameManager` owns the run (score, lives, waves, pools, collisions);
`EnemyWaveDirector` owns everything hostile that flies (spawn queues,
formations, bombers, bosses); `PlayerController` owns the ship and its
weapons; everything else is either an entity (`Invader`, `Projectile`,
`Pickup`, `MysteryUfo`) or a passive service (`HUD`, `AudioManager`,
`Starfield`, `LightningEffect`, `ExplosionEffect`) that builds its visuals in
code and only listens. There is **no physics engine involvement** — all
movement is manual integration and all collisions are manual AABB tests on
the XY plane (see *Collision model* below).

## Scene map

`SampleScene` contains 12 roots. Everything else is created at runtime:

| Root | Role |
|---|---|
| `Main Camera` | Orthographic (size 5) at z = −10 looking down +Z; post-processing enabled |
| `Directional Light` | Key light, warm, soft shadows |
| `FillLight_Cool` | Blue point fill from front-left |
| `RimLight` | Magenta directional from behind/above |
| `Global Volume` | Post stack (ACES, bloom, vignette, grain) via `GameVolumeProfile` |
| `Player` | Empty root; `PlayerController` builds the ship model in `Awake` (play mode only) |
| `EnemyWaveDirector` | Spawn queues, formations, carrier/capital scheduling |
| `GameManager` | Run state, pools, collisions, camera shake |
| `AudioManager` | Pooled procedural SFX sources |
| `HUD` | Canvas root; the UI itself is built in code at runtime |
| `Background` | `Starfield`: parallax stars + planet sprites |
| `MysteryUfo` | Bonus saucer (hidden until spawned) |

At runtime the director/player also create child hierarchies: spawned
invaders under `EnemyWaveDirector`, pools under `GameManager/Pools`
(bullets, bombs, explosions, pickups).

## System diagram

```mermaid
flowchart TD
    GM["GameManager<br/>state, score, pools, collisions"]
    DIR["EnemyWaveDirector<br/>wave queues, formations, bosses"]
    INV["Invader<br/>behaviors, health"]
    PLC["PlayerController<br/>movement, weapons"]
    PRJ["Projectile<br/>damage / pierce / velocity"]
    PICK["Pickup<br/>life / weapon"]
    HUD["HUD"]
    AUD["AudioManager"]
    FX["ExplosionEffect / FxPuff / Lightning / Beam / FloatingText"]
    UFO["MysteryUfo"]

    GM -->|spawns & owns| DIR
    GM -->|pools & feeds| PRJ
    GM -->|pools & feeds| PICK
    DIR -->|SpawnInvader| INV
    INV -->|DamageInvader kill -> score, drop roll| DIR
    PLC -->|fires| PRJ
    PRJ -->|hit test via| GM
    GM -->|collect test| PICK
    GM -->|drives| HUD
    GM -->|plays sounds on| AUD
    GM -->|spawns on events| FX
    GM -->|schedules| UFO
    DIR -->|bomb requests| GM
```

Reference direction is deliberate: entities never call the director's
*spawning* APIs back except through the manager-mediated paths
(`DamageInvader` for bullet hits, `ExplodeInvader` for deaths). `Invader`
holds a `ManagerRef` for movement queries (state, player position,
bomb-launch requests, collision checks).

## Class responsibilities

| Script | Lines | Owns | Key entry points |
|---|---|---|---|
| `GameManager.cs` (+ `.Pools` / `.Effects` / `.Collisions` partials) | ~694 total (306 main) | Run state machine, score/lives/waves, object pools, **all hit resolution**, camera shake, pause/restart, UFO scheduling. Partials split by topic: pools & pickups, FX spawning (explosions/muzzle/trails/floating text), collisions | `StartGame`, `BeginWave`, `HandleProjectile`, `CheckEnemyPlayerCollision`, `CheckPickupCollect`, `SpawnPickup`, `GetProjectile` |
| `EnemyWaveDirector.cs` (+ `.Formations` / `.Bosses` / `.Combat` partials) | ~652 total (275 main) | Wave queues, the 7 formations + carrier + capital, front-most bomb selection, drop rolls. Partials: squad formations, boss spawns/preload, damage & bomb-dropping | `StartWave`, `Spawn*`, `DamageInvader`, `ExplodeInvader`, `IsWaveFinished` |
| `PlayerController.cs` (+ `.Ship` / `.Weapons` partials) | ~612 total (279 main) | Rail movement + banking, input actions, weapon firing table, death/respawn. Partials: ship model build, all six `Fire*` weapon methods | `TryFire` per-weapon `Fire*`, `Die`, `Revive`, `ResetForNewGame` |
| `Invader.cs` (+ `.Model` partial) | ~541 total (415 main) | One enemy: model build (prefab or primitive), behavior state machine, health/damage flash. Partial: model/shield/frame building | `Initialize`, `TakeDamage`, `SetAnimationFrame`, `LaunchDiveAt`, `RollModel` |
| `Projectile.cs` (+ `.Models` / `.Emitters` / `.Motion` partials) | ~687 total (238 main) | Pooled bullet/bomb: per-style motion profiles (gravity/drag/thrust/wobble) integrated inside swept substeps, shooter-velocity inheritance, spin/roll/tumble visuals, attached missile/egg particle emitters. Partials: style models, particle emitters, motion profiles & homing | `Launch` overloads, `HasHitInvader`/`MarkInvaderHit` |
| `Pickup.cs` | ~110 | Falling power-up visuals/movement; collection resolved by manager | `DropFrom`, `ColorFor(WeaponType)` |
| `MysteryUfo.cs` | ~85 | Bonus saucer flight + warble beeps | `Spawn`, `KillByBullet` |
| `HUD.cs` | ~120 | Builds the entire UI in code (legacy `Text`), all readouts | `SetScore/SetLives/SetWeaponDisplay`, `ShowMessage` |
| `AudioManager.cs` | ~140 | 8-source pool, **synthesized** clips (no audio files) | `Play*` per event |
| `Starfield.cs` | ~170 | 3 parallax star layers + 3 drifting planet sprites | `AddStars`, planet wrap logic |
| `MaterialFactory.cs` | ~135 | Shared material creation/caching (emissive + fresnel), primitive-part builder, procedural cone mesh | `Emissive`, `Fresnel`, `Part`, `ConePart` |
| `ExplosionEffect.cs` | ~180 | Pooled layered explosions: Kenney flash/sparks/smoke/ring particle layers + voxel debris | `Play`, `PlayHitSparks` |
| `LightningEffect.cs` | ~120 | Flickering chain-lightning bolt with halo line + forked branches | `Strike`, `Regenerate` |
| `FxPuff.cs` | ~90 | Pooled one-shot particle emitters (muzzle flashes, projectile trails) | `Build`, `Play`, `Configure` |
| `FxTextures.cs` | ~45 | Kenney sprite cache (`Resources/FX`) with white-texture fallback | `Preload`, `Get`, `GetRandom` |
| `BeamEffect.cs` | ~70 | Sustained laser beam (halo + core LineRenderers, jittered) | `SetBeam`, `Hide` |
| `FloatingText.cs` | ~70 | Pooled canvas `+points` score popups (world→screen projected) | `Play` |
| `WeaponInfo.cs` | ~99 | Weapon display names/colours + per-level tuning stats single source of truth (`WeaponInfo.StatsFor`: damage/pierce/cooldown/splash/slow/DPS) | `NameFor`, `ColorFor`, `StatsFor` |
| `EnemyCatalog.cs` | ~70 | Per-species data (tint, points, model scale, bomb hatch offset, guaranteed drop) behind the `EnemyType` enum; replaces scattered `TypeIndex` int checks | `For(EnemyType)` |
| `ShipCatalog.cs` | ~60 | Ship prefab ids, one cached `Resources` loader and Mothership hull bounds; replaces `"Ships/" + name` strings everywhere | `Load`, `RandomMothership`, `MothershipHalfExtents` |
| `LootTable.cs` | ~30 | Drop chances and gift contents shared by enemy kills and the bonus saucer | `RollDrop`, `RollWeapon` |
| `ObjectPool.cs` | ~58 | Generic list-backed `ObjectPool<T>` used by all GameManager pools (first-available-wins, create-on-overflow) | `GetOrCreate`, `FindAvailable`, `CountWhere` |
| `GameMath.cs` | ~24 | Shared XY-plane helpers: AABB overlap test + degree rotation | `Overlaps`, `RotateDeg` |
| `ShipModelBuilder.cs` | ~46 | Shared prefab-ship loader (validate mesh, parent as `Model`, optional session cache) for player + invaders | `TryBuild` |

## Lifecycles and the "empty in Edit mode" rule

Components guard their build work with `Application.isPlaying`:

- `Awake` builds models/UI only in play mode. In Edit mode the scene shows
  bare roots — this is intentional (it keeps the saved scene clean and
  avoids baking runtime materials into assets). **To see anything, press Play.**
- `Start` order is handled defensively: components find each other via
  `FindAnyObjectByType` once in `Start`/`Awake` rather than relying on
  execution order. `GameManager.EnsureRefs` treats the scene as the
  composition root and logs an error instead of silently creating missing
  singletons at runtime.
- `PlayerController.OnEnable` creates its `InputActionMap` in code and
  disposes it in `OnDisable` — so deactivation (death) followed by
  reactivation (revive/restart) always rebuilds a fresh, working input map.
- Pools (bullets ×32 preloaded, bombs ×10, explosions ×24, muzzle puffs ×8,
  trail puffs ×32, floating texts ×12, pickups on demand)
  are `ObjectPool<T>` instances (`ObjectPool.cs`): first-available scan for an
  inactive instance; creation on demand is the overflow path. Projectiles
  and pickups **deactivate**, never destroy,
  when recycled; invaders are the exception (created/destroyed per spawn —
  infrequent enough that pooling them wasn't worth the complexity).

## Collision model (no physics bodies)

Deliberate, and load-bearing — don't "fix" it with colliders:

- Every entity exposes `HalfExtents` (XY half-size). `GameManager` tests
  AABB overlap against the projectile's position each substep.
- Projectiles move in **swept substeps** (≤0.15 units per check) so nothing
  tunnels at low FPS. Pierce projectiles additionally record every invader
  they've hit — without that, a lance would damage the same invader on
  consecutive substeps while passing through.
- Priority inside `HandleProjectile` for player bullets: UFO → invaders →
  enemy bombs (interception) → despawn. For enemy bombs: player → ground.
- Enemy↔player and pickup↔player use the same AABB test, run from the
  moving entity's `Update` (`CheckEnemyPlayerCollision`,
  `CheckPickupCollect`) so collection/death timing follows movement.
- Colliders on primitive parts are destroyed at build time by
  `MaterialFactory.Part` precisely so stray physics objects never exist.

## Coordinate system

- Gameplay lives on the **XY plane at z ≈ 0**. The orthographic camera
  (half-height 5) sits at z = −10 looking toward +Z; `HalfWidth =
  5 × aspect` is computed live from the camera, so playfield width adapts
  to the window (desktop/landscape assumed).
- Depth dressing goes to **positive Z** (behind the plane): starfield
  layers z 3–12, planets z 9–11.5. Lightning is forced to z = −0.6 so it
  always overlays ships. Bullet spawn keeps a −0.1 z offset from the nose.
- "Down-screen" is −Y everywhere: enemies fall toward −Y, the player sits
  at `PlayerStartY = −3.9`, ground impacts resolve at `GroundY = −4.62`.

## Configuration assets (no code wiring needed)

| Asset | Role |
|---|---|
| `Assets/Settings/PC_RPAsset.asset` | Desktop URP pipeline (HDR grading, tuned shadows) |
| `Assets/Settings/Mobile_RPAsset.asset` | Template leftover; untouched |
| `Assets/Settings/GameVolumeProfile.asset` | ACES + bloom + vignette + grain (see rendering doc) |
| `Assets/Settings/SpaceSky.mat` | Dark procedural sky driving ambient/reflections |
| `Assets/Settings/DefaultVolumeProfile.asset` | Template leftover, unused |
| `ProjectSettings/EditorSettings.asset` | **Enter Play Mode options: domain reload disabled** — several code patterns depend on this (see debugging doc) |
