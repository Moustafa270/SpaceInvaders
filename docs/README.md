# Space Invaders — Developer Documentation

3D-in-2D arcade shooter (Unity 6000.7, URP): manual XY-plane movement and
AABB collisions, real 3D models over a parallax background, endless waves
with a carrier boss and capital mothership.

> Written against the code as-is. When behaviour changes, update the owning
> doc in the same commit.

## Installation

**Prerequisites:** Git with [Git LFS](https://git-lfs.com) installed *before*
cloning (Windows: Git for Windows bundles it; enable the Git LFS component,
then run `git lfs install` once), and Unity **6000.7.0f1** via Unity Hub.

1. Clone the repo (**don’t download the GitHub ZIP** — ZIPs exclude LFS
   objects, so the 65 LFS files (PNG/OGG textures/audio, ~10 MB) would arrive
   as pointer text):

   ```sh
   git clone https://github.com/forge34/SpaceInvaders.git
   ```

   Already cloned without LFS? `git lfs install && git lfs pull` fixes it.
2. Open `SpaceInvaders/` in Unity 6000.7.0f1 and let the first import finish
   (the embedded packages under `Packages/` ship with the repo).
3. Open `Assets/Scenes/SampleScene.unity` and press **Play** — Edit mode
   intentionally shows bare roots. That’s the whole install; the game runs.

**Optional: full ship models.** Fresh clones fall back to primitive-built
ships by design (the packs are gitignored for licensing — see
[rendering-and-assets.md](rendering-and-assets.md)). To restore the real
models, install from the Asset Store into the gitignored folders (don’t
commit them):

- [Jackpot Sci-Fi Ship Pack](https://assetstore.unity.com/packages/3d/vehicles/space/jackpot-sci-fi-ship-pack-421608)
  → `Assets/JackpotAssets/`. The committed prefabs reference the pack’s own
  GUIDs, so enemy/boss models appear automatically.
- [SPARROW Fighter Spacecraft](https://assetstore.unity.com/packages/3d/vehicles/space/sparrow-fighter-spacecraft-224336)
  → `Assets/Sparrow_Fighter/`. Note: the committed player prefab references a
  locally cloned mesh asset, so on a fresh clone the player ship may keep the
  primitive fallback even with the pack installed (enemies are unaffected).

Kenney planets/particles/sounds are already committed under `Assets/Resources/`
(given LFS was pulled) — nothing to install.

**Build:** `File > Build Settings` — `SampleScene` is already the only
enabled scene and PC is the only quality level.

**Troubleshooting:** primitive ships on a fresh clone, tiny text-file
PNGs/OGGs (LFS pointers), and empty Edit mode are all expected — see
[tuning-and-debugging.md](tuning-and-debugging.md).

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
