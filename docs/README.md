# Space Invaders — Developer Documentation

3D-in-2D arcade shooter (Unity 6000.7, URP): manual XY-plane movement and
AABB collisions, real 3D models over a parallax background, endless waves
with a carrier boss and capital mothership.

> Written against the code as-is. When behaviour changes, update the owning
> doc in the same commit.

## Running

1. Open `SpaceInvaders/` in Unity 6000.7.0f1.
2. Open `Assets/Scenes/SampleScene.unity` (only scene).
3. Press **Play** (Edit mode intentionally shows bare roots).

> Fresh clones lack the gitignored model packs (licensing) and fall back to
> primitive models — see [rendering-and-assets.md](rendering-and-assets.md).

## Controls

| Input | Action |
|---|---|
| `A`/`D`, `←`/`→`, left stick | Move on the rail |
| `Space`, gamepad South, mouse | Fire (Laser is hold-to-fire) |
| `Esc`/`P` | Pause / resume |
| `R` | Restart run |

## Where things live

| Path | What |
|---|---|
| `Assets/Scripts/` | All gameplay code; large classes split into topic partials — see [architecture.md](architecture.md) |
| `Assets/Scenes/SampleScene.unity` | Scene roots only; most objects built at runtime |
| `Assets/Settings/` | URP assets, `GameVolumeProfile`, `SpaceSky` |
| `Assets/Resources/Ships/` | Prepared ship prefabs (incl. bosses) |
| `Assets/Resources/Planets/`, `FX/`, `Audio/SFX/` | Kenney planets, particle sprites, SFX clips |
| `Assets/Shaders/NeonFresnel.shader` | Rim shader for primitives |
| `Assets/Models/ASSET_SHOPPING_LIST.md` | Used assets only, with source + in-repo links |

Gitignored on the dev machine, not in the repo: `JackpotAssets/`, `Sparrow_Fighter/`.

## Documentation map

| File | Contents |
|---|---|
| [architecture.md](architecture.md) | Scene/classes, lifecycles, pooling, collision model |
| [gameplay.md](gameplay.md) | Run flow, waves/formations, archetypes, weapons, pickups, scoring, HUD |
| [rendering-and-assets.md](rendering-and-assets.md) | URP/lighting/post, background/FX, asset-prep pipeline |
| [tuning-and-debugging.md](tuning-and-debugging.md) | Tuning constants + debugging pitfalls |
| [history.md](history.md) | Release tags + branch/tag workflow |

## Where do I change X?

- Enemy speed/pacing → `EnemyWaveDirector` (`DescentSpeedFactor`, `SpeedScale`, spawn gaps)
- Weapon damage/cooldown → `Fire*` methods in `PlayerController` (+ `WeaponInfo.StatsFor`)
- Drop rates → `PickupDropChance` / `WeaponDropShare` in `EnemyWaveDirector`
- Boss tuning → `SpawnCarrier` / `SpawnCapital` in `EnemyWaveDirector`
- Lighting/post → `GameVolumeProfile.asset`, scene lights, `MaterialFactory.Fresnel`
- Ship size → prepared prefab scale in `Assets/Resources/Ships/`
- Score/lives → `GameManager` (`ExtraLifeAt`, `lives`)

## Conventions

- Branch → commits → merge to `main` → annotated tag → push → delete branch (see [history.md](history.md)).
- Commit `.meta` files with their assets. Never commit `Library/`, `Temp/`, logs, or gitignored packs (binaries use Git LFS).
- Docs ride along: behaviour change without a doc update is unfinished. Factual one-liners suffice; restructure only when architecture changes.
