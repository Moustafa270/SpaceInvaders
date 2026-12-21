# Asset shopping list — assets the game actually uses

Only runtime-loaded assets, each linked to its committed files and original
source. (`Assets/Sparrow_Fighter/` is gitignored, so that link only resolves
on the dev machine; everything under `Assets/Resources/` is committed. Code
falls back to primitives when a local pack is absent.)

## Jackpot Sci-Fi Ship Pack — Unity Asset Store, Jackpot Creations

Source: [assetstore.unity.com/packages/3d/vehicles/space/jackpot-sci-fi-ship-pack-421608](https://assetstore.unity.com/packages/3d/vehicles/space/jackpot-sci-fi-ship-pack-421608).
Raw pack local-only/gitignored (`Assets/JackpotAssets/`); prepared variants
in [`Assets/Resources/Ships/`](../Resources/Ships/), loaded via
[`ShipCatalog.cs`](../Scripts/ShipCatalog.cs) (demo scripts stripped, URP
materials, width-normalized, nose-down). 12 of 13 ships used:

| Ship | Used as | Prefab |
|---|---|---|
| Kestrel | Line centre, vee leader | [Kestrel.prefab](../Resources/Ships/Kestrel.prefab) |
| Azurite | Line/vee wings | [Azurite.prefab](../Resources/Ships/Azurite.prefab) |
| Starling | Sine formation | [Starling.prefab](../Resources/Ships/Starling.prefab) |
| Lancer | Dive column | [Lancer.prefab](../Resources/Ships/Lancer.prefab) |
| Hornet | Dive column (squid) | [Hornet.prefab](../Resources/Ships/Hornet.prefab) |
| Nightjar | Corner sweep | [Nightjar.prefab](../Resources/Ships/Nightjar.prefab) |
| Sentry | Holders (wings) | [Sentry.prefab](../Resources/Ships/Sentry.prefab) |
| Bulwark | Holders (centre) | [Bulwark.prefab](../Resources/Ships/Bulwark.prefab) |
| Dustwing | Carrier minis, dive tail | [Dustwing.prefab](../Resources/Ships/Dustwing.prefab) |
| Ironhold | MotherCarrier boss | [Ironhold.prefab](../Resources/Ships/Ironhold.prefab) |
| Meridian | Mothership crosser | [Meridian.prefab](../Resources/Ships/Meridian.prefab) |
| Sovereign | Mothership crosser | [Sovereign.prefab](../Resources/Ships/Sovereign.prefab) |

## SPARROW Fighter Spacecraft — Unity Asset Store, Ebal Studios

Source: [assetstore.unity.com/packages/3d/vehicles/space/sparrow-fighter-spacecraft-224336](https://assetstore.unity.com/packages/3d/vehicles/space/sparrow-fighter-spacecraft-224336)
(not "Star Sparrow Modular Spaceship"). Player ship, loaded by
[`PlayerController.Ship.cs`](../Scripts/PlayerController.Ship.cs). Orange
variant only; pack pruned, mesh preserved as
[Sparrow_Fighter.asset](../Sparrow_Fighter/Meshes/Sparrow_Fighter.asset),
PBR maps downscaled to 1024² PNGs:

- [Sparrow.prefab](../Resources/Ships/Sparrow.prefab) — width-normalized 2.20, dorsal pose
- [Sparrow_URP.mat](../Resources/Ships/Materials/Sparrow_URP.mat) — URP Lit, metallic dialled down
- Textures (`Assets/Resources/Ships/Textures/Sparrow/`): `Sparrow_orange.png`,
  `_normal`, `_metallicSmoothness`, `_emissive`, `_AO`

## Kenney — CC0 (attribution not required)

- **Planets 1.0** — [kenney.nl/assets/planets](https://kenney.nl/assets/planets).
  All 10 (`planet00.png`–`planet09.png`) in
  [`Assets/Resources/Planets/`](../Resources/Planets/), random texture per
  wrap via [`Starfield.cs`](../Scripts/Starfield.cs). Pack `Parts/` overlays unused.
- **Particle Pack** — [kenney.nl/assets/particle-pack](https://kenney.nl/assets/particle-pack).
  15 sprites in [`Assets/Resources/FX/`](../Resources/FX/), loaded by
  [`FxTextures.cs`](../Scripts/FxTextures.cs): `fire_01`, `spark_01`,
  `smoke_01/03/05/07`, `circle_01` (explosions), `muzzle_01–03` (flashes),
  `trace_01–03`, `flame_01` (trails), `light_01` (halos). Raw pack stays in `Downloads/`.
- **Sci-Fi Sounds 1.0** — [kenney.nl/assets/sci-fi-sounds](https://kenney.nl/assets/sci-fi-sounds);
  licence: [KenneySciFiSounds_License.txt](../Resources/Audio/SFX/KenneySciFiSounds_License.txt).
  31 clips in [`Assets/Resources/Audio/SFX/`](../Resources/Audio/SFX/), loaded by
  [`AudioManager.cs`](../Scripts/AudioManager.cs): `laserRetro_*` (shoot),
  `laserSmall_*` (machine gun), `laserLarge_*` (neutron/enemy), `impactMetal_*`
  (hits), `explosionCrunch_*` (explosions), `forceField_*` (shield),
  `lowFrequency_explosion_000` (death) — 5 variants each unless noted.

## Rules

- Never commit a raw Asset Store pack — only prepared derivatives under
  `Assets/Resources/`. Full prep pipeline:
  [rendering-and-assets.md](../../docs/rendering-and-assets.md).
- New assets: verify licence, record source URL + licence here; CC-BY also
  needs an in-game credit.
- Bullets/bombs/shields/explosions stay emissive primitives under the FX
  sprites — models read worse at this size.
