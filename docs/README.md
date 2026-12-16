# Space Invaders — Developer Documentation

A 3D-in-2D arcade shooter built in Unity 6000.7 (URP): classic Space Invaders
movement and shooting on a flat 2D plane, rendered with real 3D models,
cinematic lighting, and a scrolling parallax background. Waves of enemy
formations descend from the top; you shoot them down, catch falling pickups
(extra lives, six weapon types), and survive escalating waves featuring an
Ironhold carrier boss and a giant Jackpot-capital mothership.

> **These docs describe the code as it is today.** Every statistic was checked
> against the sources at the time of writing. When you change behaviour,
> update the matching doc in the same commit (see the maintenance convention
> at the bottom).

## Running the game

1. Open the project (`SpaceInvaders/`) in Unity 6000.7.0f1.
2. Open `Assets/Scenes/SampleScene.unity` (the only scene; it's in Build Settings).
3. Press **Play**. There is no build step for the editor loop.

> **First-time clones:** several model packs are gitignored for licensing
> reasons (see [rendering-and-assets.md](rendering-and-assets.md)). The game
> runs without them — code falls back to primitive-built models. You'll see
> the carrier/mothership bosses and Jackpot ships only if the pack is present locally.

## Controls

| Input | Action |
|---|---|
| `A` / `D`, `←` / `→`, or left stick | Move along the bottom rail |
| `Space`, gamepad `South` button, or mouse click | Fire current weapon |
| `Esc` or `P` | Pause / resume |
| `R` | Restart run immediately |

## Where things live

| Path | What |
|---|---|
| `Assets/Scripts/` | All gameplay code (33 C# files, ~5,040 lines; the large classes are split into topic partials, e.g. `GameManager.Pools.cs`, plus shared helpers `Pool.cs` / `GameMath.cs` / `ShipModelBuilder.cs`) — see [architecture.md](architecture.md) |
| `Assets/Scenes/SampleScene.unity` | The whole game scene (roots only; most objects are built at runtime) |
| `Assets/Settings/` | URP pipeline assets, `GameVolumeProfile`, `SpaceSky` |
| `Assets/Resources/Planets/` | Kenney planet sprite PNGs (background) |
| `Assets/Resources/Ships/` | Prepared ship prefabs (incl. Ironhold carrier + Meridian/Sovereign motherships) |
| `Assets/Shaders/NeonFresnel.shader` | Custom fresnel-rim shader for the neon primitives |
| `Assets/Models/ASSET_SHOPPING_LIST.md` | Asset sourcing log + model slot specs |
| `ProjectSettings/` | Unity project settings (enter-play-mode options matter — see debugging doc) |

Gitignored local packs (present in `Assets/` on the dev machine, **not** in
the repo): `R35/`, `JackpotAssets/`, `F3_Corvette/`, `PolyAnarchy/`,
`SF_Fighter/`, `Sparrow_Fighter/`, `USS-Virginia/`. The Kenney Space Kit sits
in `Downloads/` and has not been imported.

## Documentation map

| File | Contents |
|---|---|
| [architecture.md](architecture.md) | Scene map, class responsibilities, dependency flow, lifecycles, pooling, the manual-AABB collision model |
| [gameplay.md](gameplay.md) | Game loop/state flow, waves & formations, enemy behaviors, weapons & pickups, scoring/lives, input, HUD |
| [rendering-and-assets.md](rendering-and-assets.md) | URP setup, lighting rig, post-processing, fresnel shader, starfield/planets, and the end-to-end asset-prep pipeline with fallbacks |
| [tuning-and-debugging.md](tuning-and-debugging.md) | Registry of tuning constants, verification recipes, and the pitfalls this codebase teaches the hard way |
| [history.md](history.md) | Release timeline (git tags) and the branching/release workflow |

## "Where do I change X?"

- **Enemy speed / spawn pacing** → `EnemyWaveDirector` (`DescentSpeedFactor`, `SpeedScale`, spawn gaps)
- **A weapon's damage/cooldown** → the `Fire*` methods in `PlayerController`
- **Drop rates** → `PickupDropChance` / `WeaponDropShare` in `EnemyWaveDirector`
- **Carrier/capital boss tuning** → `SpawnCarrier` / `SpawnCapital` in `EnemyWaveDirector`
- **Lighting/post look** → `Assets/Settings/GameVolumeProfile.asset`, lights in the scene, fresnel constants in `MaterialFactory.Fresnel`
- **A ship's on-screen size** → its prepared prefab scale in `Assets/Resources/Ships/`
- **Score/lives/extra-life threshold** → `GameManager` (`ExtraLifeAt`, `lives` handling)

## Conventions

- **Branch → commits → merge to `main` → tag → push → delete branch.** Tags are
  the release markers (`v1.0-playable` … `v1.10-flow`, see [history.md](history.md)).
- **Commit `.meta` files with their assets.** Never commit `Library/`, `Temp/`,
  logs, or the gitignored asset packs (binary assets are covered by Git LFS).
- **Docs ride along:** a behaviour change without a doc update is an
  unfinished change. One-line factual corrections to tuning numbers are enough;
  restructure docs only when the architecture actually changes.
