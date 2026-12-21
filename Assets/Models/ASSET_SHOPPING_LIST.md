# Asset shopping list — assets the game actually uses

Only assets loaded at runtime are listed here. Retired packs and the old
unfilled wishlist slots (player cannon, invader A/B/C, mystery UFO) were
removed — every one of those slots is now filled by a pack below. Each entry
links to the prepared files committed in this repo and, where the source page
could be verified, to the original download page.

Code falls back to primitive-built models when a local-only pack is absent
(fresh clone), so a missing link target under a gitignored pack folder is
expected — the committed derivatives under `Assets/Resources/` are the ones
the game loads.

## JackpotAssets FreeShipPack (Unity Asset Store, Jackpot Creations)

LOCAL ONLY, gitignored (`Assets/JackpotAssets/`): Asset Store licence does
not allow redistributing the raw pack in this public repo. Prepared variants
live in [`Assets/Resources/Ships/`](../Resources/Ships/) (demo scripts
stripped, materials already URP, width-normalized per role, nose-down for
enemies) and are loaded via
[`ShipCatalog.cs`](../Scripts/ShipCatalog.cs). Twelve of the pack's thirteen
ships are used:

| Ship | Used as | Prepared prefab |
|------|---------|-----------------|
| Kestrel | Line-formation centre, vee leader | [Kestrel.prefab](../Resources/Ships/Kestrel.prefab) |
| Azurite | Line wings, vee wings | [Azurite.prefab](../Resources/Ships/Azurite.prefab) |
| Starling | Sine formation | [Starling.prefab](../Resources/Ships/Starling.prefab) |
| Lancer | Dive column (crab/octopus) | [Lancer.prefab](../Resources/Ships/Lancer.prefab) |
| Hornet | Dive column (squid) | [Hornet.prefab](../Resources/Ships/Hornet.prefab) |
| Nightjar | Sweep formation | [Nightjar.prefab](../Resources/Ships/Nightjar.prefab) |
| Sentry | Holders (wings) | [Sentry.prefab](../Resources/Ships/Sentry.prefab) |
| Bulwark | Holders (centre) | [Bulwark.prefab](../Resources/Ships/Bulwark.prefab) |
| Dustwing | Carrier minis, dive-column tail | [Dustwing.prefab](../Resources/Ships/Dustwing.prefab) |
| Ironhold | MotherCarrier boss | [Ironhold.prefab](../Resources/Ships/Ironhold.prefab) |
| Meridian | Mothership crosser (alternating) | [Meridian.prefab](../Resources/Ships/Meridian.prefab) |
| Sovereign | Mothership crosser (alternating) | [Sovereign.prefab](../Resources/Ships/Sovereign.prefab) |

- Source: [Jackpot Sci-Fi Ship Pack](https://assetstore.unity.com/packages/3d/vehicles/space/jackpot-sci-fi-ship-pack-421608)
  on the Unity Asset Store, by Jackpot Creations.
- Boss sizing/hitboxes: `ShipCatalog.BossScale` in
  [`ShipCatalog.cs`](../Scripts/ShipCatalog.cs).

## Sparrow Fighter (Ebal Studios, Unity Asset Store)

LOCAL ONLY, gitignored (`Assets/Sparrow_Fighter/`). Player ship, loaded by
[`PlayerController.Ship.cs`](../Scripts/PlayerController.Ship.cs). Only the
orange variant is used; the source pack was pruned in cleanup, so the mesh
survives as a cloned asset and the PBR maps were downscaled to 1024² PNGs
with the author's importer settings:

- Mesh: [Sparrow_Fighter.asset](../Sparrow_Fighter/Meshes/Sparrow_Fighter.asset)
- Prefab: [Sparrow.prefab](../Resources/Ships/Sparrow.prefab)
  (width-normalized to 2.20, centred, dorsal pose Euler (270,0,0))
- Material: [Sparrow_URP.mat](../Resources/Ships/Materials/Sparrow_URP.mat)
  (URP Lit, _Metallic 0.35 / _Smoothness 0.75 dialled down from the author's
  full-metal maps)
- Textures in [`Assets/Resources/Ships/Textures/Sparrow/`](../Resources/Ships/Textures/Sparrow/):
  [Sparrow_orange.png](../Resources/Ships/Textures/Sparrow/Sparrow_orange.png) ·
  [Sparrow_normal.png](../Resources/Ships/Textures/Sparrow/Sparrow_normal.png) ·
  [Sparrow_metallicSmoothness.png](../Resources/Ships/Textures/Sparrow/Sparrow_metallicSmoothness.png) ·
  [Sparrow_emissive.png](../Resources/Ships/Textures/Sparrow/Sparrow_emissive.png) ·
  [Sparrow_AO.png](../Resources/Ships/Textures/Sparrow/Sparrow_AO.png)
- Source: [SPARROW Fighter Spacecraft](https://assetstore.unity.com/packages/3d/vehicles/space/sparrow-fighter-spacecraft-224336)
  on the Unity Asset Store, by Ebal Studios (not the separate
  "Star Sparrow Modular Spaceship").

## Kenney Planets 1.0 (Kenney.nl, CC0)

- Source: [kenney.nl/assets/planets](https://kenney.nl/assets/planets) — CC0,
  attribution not required (credited voluntarily).
- Used: all 10 finished planets in
  [`Assets/Resources/Planets/`](../Resources/Planets/), shown as drifting
  background sprites by [`Starfield.cs`](../Scripts/Starfield.cs) with a
  random texture on each wrap:
  [planet00.png](../Resources/Planets/planet00.png) ·
  [planet01.png](../Resources/Planets/planet01.png) ·
  [planet02.png](../Resources/Planets/planet02.png) ·
  [planet03.png](../Resources/Planets/planet03.png) ·
  [planet04.png](../Resources/Planets/planet04.png) ·
  [planet05.png](../Resources/Planets/planet05.png) ·
  [planet06.png](../Resources/Planets/planet06.png) ·
  [planet07.png](../Resources/Planets/planet07.png) ·
  [planet08.png](../Resources/Planets/planet08.png) ·
  [planet09.png](../Resources/Planets/planet09.png)
- The pack's `Parts/` compositing overlays were not used.

## Kenney Particle Pack (Kenney.nl, CC0)

- Source: [kenney.nl/assets/particle-pack](https://kenney.nl/assets/particle-pack)
  — CC0, attribution not required.
- Used: the 15-sprite subset committed in
  [`Assets/Resources/FX/`](../Resources/FX/), loaded once by
  [`FxTextures.cs`](../Scripts/FxTextures.cs) and rendered with the custom
  `Custom/FxUnlit` shader:
  explosion layers — [fire_01.png](../Resources/FX/fire_01.png) (flash core) ·
  [spark_01.png](../Resources/FX/spark_01.png) (sparks) ·
  [smoke_01.png](../Resources/FX/smoke_01.png) (smoke) ·
  [circle_01.png](../Resources/FX/circle_01.png) (shockwave ring);
  muzzle flashes — [muzzle_01.png](../Resources/FX/muzzle_01.png) ·
  [muzzle_02.png](../Resources/FX/muzzle_02.png) ·
  [muzzle_03.png](../Resources/FX/muzzle_03.png);
  trails/ghosts — [trace_01.png](../Resources/FX/trace_01.png) ·
  [trace_02.png](../Resources/FX/trace_02.png) ·
  [trace_03.png](../Resources/FX/trace_03.png) ·
  [flame_01.png](../Resources/FX/flame_01.png) ·
  [smoke_03.png](../Resources/FX/smoke_03.png) ·
  [smoke_05.png](../Resources/FX/smoke_05.png) ·
  [smoke_07.png](../Resources/FX/smoke_07.png);
  halos — [light_01.png](../Resources/FX/light_01.png).
- The raw pack stays in `Downloads/` on the dev machine; only this used
  subset is committed.

## Kenney Sci-Fi Sounds 1.0 (Kenney.nl, CC0)

- Source: [kenney.nl/assets/sci-fi-sounds](https://kenney.nl/assets/sci-fi-sounds)
  — CC0, attribution not required. Licence text as shipped with the pack:
  [KenneySciFiSounds_License.txt](../Resources/Audio/SFX/KenneySciFiSounds_License.txt).
- Used: all 31 clips in [`Assets/Resources/Audio/SFX/`](../Resources/Audio/SFX/),
  auto-loaded by [`AudioManager.cs`](../Scripts/AudioManager.cs) into the
  shoot/hit/explosion variant pools:
  [laserRetro_000.ogg](../Resources/Audio/SFX/laserRetro_000.ogg) ·
  [laserRetro_001.ogg](../Resources/Audio/SFX/laserRetro_001.ogg) ·
  [laserRetro_002.ogg](../Resources/Audio/SFX/laserRetro_002.ogg) ·
  [laserRetro_003.ogg](../Resources/Audio/SFX/laserRetro_003.ogg) ·
  [laserRetro_004.ogg](../Resources/Audio/SFX/laserRetro_004.ogg) (player shoot) ·
  [laserSmall_000.ogg](../Resources/Audio/SFX/laserSmall_000.ogg) ·
  [laserSmall_001.ogg](../Resources/Audio/SFX/laserSmall_001.ogg) ·
  [laserSmall_002.ogg](../Resources/Audio/SFX/laserSmall_002.ogg) ·
  [laserSmall_003.ogg](../Resources/Audio/SFX/laserSmall_003.ogg) ·
  [laserSmall_004.ogg](../Resources/Audio/SFX/laserSmall_004.ogg) (machine gun) ·
  [laserLarge_000.ogg](../Resources/Audio/SFX/laserLarge_000.ogg) ·
  [laserLarge_001.ogg](../Resources/Audio/SFX/laserLarge_001.ogg) ·
  [laserLarge_002.ogg](../Resources/Audio/SFX/laserLarge_002.ogg) ·
  [laserLarge_003.ogg](../Resources/Audio/SFX/laserLarge_003.ogg) ·
  [laserLarge_004.ogg](../Resources/Audio/SFX/laserLarge_004.ogg) (neutron orb / enemy shoot) ·
  [impactMetal_000.ogg](../Resources/Audio/SFX/impactMetal_000.ogg) ·
  [impactMetal_001.ogg](../Resources/Audio/SFX/impactMetal_001.ogg) ·
  [impactMetal_002.ogg](../Resources/Audio/SFX/impactMetal_002.ogg) ·
  [impactMetal_003.ogg](../Resources/Audio/SFX/impactMetal_003.ogg) ·
  [impactMetal_004.ogg](../Resources/Audio/SFX/impactMetal_004.ogg) (hits) ·
  [explosionCrunch_000.ogg](../Resources/Audio/SFX/explosionCrunch_000.ogg) ·
  [explosionCrunch_001.ogg](../Resources/Audio/SFX/explosionCrunch_001.ogg) ·
  [explosionCrunch_002.ogg](../Resources/Audio/SFX/explosionCrunch_002.ogg) ·
  [explosionCrunch_003.ogg](../Resources/Audio/SFX/explosionCrunch_003.ogg) ·
  [explosionCrunch_004.ogg](../Resources/Audio/SFX/explosionCrunch_004.ogg) (explosions / armour crack) ·
  [forceField_000.ogg](../Resources/Audio/SFX/forceField_000.ogg) ·
  [forceField_001.ogg](../Resources/Audio/SFX/forceField_001.ogg) ·
  [forceField_002.ogg](../Resources/Audio/SFX/forceField_002.ogg) ·
  [forceField_003.ogg](../Resources/Audio/SFX/forceField_003.ogg) ·
  [forceField_004.ogg](../Resources/Audio/SFX/forceField_004.ogg) (shield clang) ·
  [lowFrequency_explosion_000.ogg](../Resources/Audio/SFX/lowFrequency_explosion_000.ogg) (player death).

## Handling rules

- Never commit a raw Asset Store pack; packs stay in gitignored folders and
  only slim prepared derivatives under `Assets/Resources/` are committed.
  The full prep pipeline (canonical copy, texture downscale, URP materials,
  normalize, Resources loading with primitive fallback) is documented in
  [rendering-and-assets.md](../../docs/rendering-and-assets.md).
- Before using any future asset, verify its licence and record its source
  URL and licence here; CC-BY assets also need an in-game credit.
- Bullets, bombs, shields, and explosions intentionally stay emissive
  primitives underneath the FX sprites — they read better than models at
  this size.
