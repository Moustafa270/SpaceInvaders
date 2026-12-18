# Downloaded 3D model shopping list

The game currently uses primitive-built placeholder models so it is fully
playable today. Every entity has a `Model` child transform — replace that
child's visuals with a downloaded mesh (or swap the primitives under it) and
gameplay, colliders (manual AABB half-extents), and animation keep working.

## Needed models

| Slot | Suggested filename | Target size (world units) | Notes |
|------|--------------------|---------------------------|-------|
| Player cannon | `player_cannon.fbx` / `.glb` | ~2.0 wide × 0.9 tall | Faces the camera (-Z front); pivot at ship centre |
| Invader type A (squid, top row, purple) | `invader_squid.fbx` | ~0.9 wide × 1.1 tall |  |
| Invader type B (crab, cyan) | `invader_crab.fbx` | ~0.9 wide × 1.1 tall |  |
| Invader type C (octopus, green) | `invader_octopus.fbx` | ~0.9 wide × 1.1 tall | One alien mesh recolored 3 ways also works |
| Mystery UFO | `ufo.fbx` | ~1.6 wide × 0.5 tall | Saucer/dome style |

Bullets, bombs, shields, and explosions intentionally stay as emissive
primitives — they read better than models at this size.

### Sourcing suggestions (verify license before use)

- Kenney.nl "Space Kit" and similar packs — CC0
- Unity Asset Store — filter by Free
- itch.io — CC0 / CC-BY game assets
- Sketchfab downloadable — CC-BY usually; usable via Unity MCP
  `import_model` if a Sketchfab token is configured (activate the
  `asset_gen` tool group first), attribution required

## Import rules

- Formats: FBX, OBJ, or glTF/GLB. Git LFS already tracks these (`*.fbx`,
  `*.obj`, audio, images in `.gitattributes`).
- Scale in Unity so the mesh matches the target size above; keep the pivot
  at the model's centre. The model's front must face -Z (toward camera).
- Materials: URP Lit, mostly dark base + emissive accents for the neon look.
- Remove rigs/animators — models are static; motion is code-driven.
- Record every asset below with its source URL and license before committing.
  If a license is CC-BY, add the credit to the in-game credits line as well.

## Sourcing log

- **DropShip R35 v1.0** (Asset Store product 121438) — LOCAL ONLY, gitignored
  (`Assets/R35/`): Asset Store license does not allow redistributing the raw
  pack in this public repo. Prep done locally: deduped FBX copies, downscaled
  the 4 used PBR maps (Diffuse1, Normal, Metallic, Glow) from 4096²/48MB TIFF
  to 1024² PNG (~2.5 MB total) in `Assets/R35/Textures/Small/` with the
  author's importer settings, built a URP Lit material (`R35_URP.mat`) and a
  carrier variant prefab (`Assets/Resources/CarrierDropship.prefab`, landing
  gear hidden, scale 0.24, nose-down). Game code loads it via Resources and
  falls back to a primitive carrier model when the pack is absent (fresh clone).
  RETIRED as carrier boss in favour of the Jackpot Ironhold; prepared
  derivative removed from Resources/, source pack removed in cleanup.
- **JackpotAssets FreeShipPack** (13 ships) — LOCAL ONLY, gitignored
  (`Assets/JackpotAssets/`): Asset Store pack, same handling as R35 above.
  Prepared variants in `Assets/Resources/Ships/` (demo scripts stripped,
  materials already URP, width-normalized per role, nose-down for enemies):
  Azurite (line/vee wings), Kestrel (vee leader/line centre), Starling
  (sine), Lancer (dive), Hornet (dive tail), Nightjar (sweep), Sentry +
  Bulwark (holders), Dustwing (carrier minis), Thresher (retired as player
  in favour of the Sparrow below; prepared prefab removed). Capitals
  Ironhold/Meridian/Sovereign prepped as bosses (bounds-fit to their
  hitboxes, recentered, nose-down Euler (90,180,0) like the other ships):
  Ironhold = MotherCarrier (1.52×3.75), Meridian (1.77×5.00) and Sovereign
  (1.98×5.00) = alternating Mothership crossers. Code falls
  back to primitive models when the pack is absent (fresh clone).
- **F3 Corvette** (Asset Store) — LOCAL ONLY, gitignored (`Assets/F3_Corvette/`).
  Prep done locally: kept one FBX (Red), downscaled the used PBR maps
  (4 colour diffuses + Normal/Metallic/Glow/AO) from 2048² TIFFs to 1024² PNGs
  in `Textures/Small/` with author importer settings, built 4 URP Lit colour
  materials (`Assets/Resources/Ships/Materials/F3_*_URP.mat`) and the prepared
  capital prefab (`Assets/Resources/Ships/F3Corvette.prefab`, length-normalized
  to 4.5, dorsal pose). Hostile top-crosser boss in game; random colour per
  appearance; primitive fallback when absent (fresh clone).
  RETIRED as mothership in favour of the Jackpot Meridian/Sovereign;
  prepared derivative + colour materials removed from Resources/;
  source pack removed in cleanup.
- **Sparrow Fighter** (Ebal Studios single-ship pack — NOT the separate
  "Star Sparrow Modular Spaceship" 73167) — LOCAL ONLY, gitignored
  (`Assets/Sparrow_Fighter/`). Prep done locally: orange FBX mesh (24,408
  tris; preserved as a cloned mesh asset
  `Assets/Sparrow_Fighter/Meshes/Sparrow_Fighter.asset` when the source pack
  was pruned in cleanup — PSD, source TIFFs and blue/grey variants deleted),
  downscaled the used 4096² TIFF PBR maps
  to 1024² PNGs in `Assets/Resources/Ships/Textures/Sparrow/` (metallic +
  inverted roughness packed into _MetallicGlossMap, normals renormalized),
  built a URP Lit material (`Assets/Resources/Ships/Materials/Sparrow_URP.mat`,
  _Metallic 0.35 / _Smoothness 0.75 dialled down from the author's full-metal
  maps so it reads under game lighting) and the player prefab
  (`Assets/Resources/Ships/Sparrow.prefab`, width-normalized to 2.20 —
  bounds 2.20×2.07×1.07, centred, dorsal pose Euler (270,0,0) like the
  Thresher). Player ship in game; primitive fallback when the pack is absent
  (fresh clone).
- **Kenney Planets 1.0** (2022, Kenney.nl) — CC0 (attribution not required,
  credited voluntarily). Used: all 10 finished planets
  (`planet00.png`–`planet09.png`, 1280×1280, transparent) copied to
  `Assets/Resources/Planets/`, shown as drifting background sprites in
  `Starfield.cs` with a random texture on each wrap. Source pack:
  `kenney_planets` (Downloads), `Planets/` folder. The pack's `Parts/`
  compositing overlays were not used.
