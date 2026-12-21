# Rendering and Assets

## Pipeline

URP quality **PC** (`PC_RPAsset`): Linear + HighDynamicRange grading, soft
shadows (distance 28, 2 cascades), extra-light budget 4, MSAA off, sole
renderer feature **SSAO** (`PC_Renderer`). Camera clears solid dark colour.
Post-processing (`GameVolumeProfile`, on camera
`UniversalAdditionalCameraData`): ACES tonemapping, contrast +8 /
saturation +5, bloom (threshold 1.1, intensity/scatter 0.7), vignette 0.38,
film grain 0.12. Only HDR emissives bloom; unlit sprites are graded
tonemapping-side only (planets visibly mute under ACES — intended). The
Mobile RP asset is unused; builds inherit the editor's quality level.

## Lighting

| Light | Settings | Role |
|---|---|---|
| Directional (key) | 2.6, warm `(1, .96, .9)`, soft shadows | Models PBR self-shadowing |
| `FillLight_Cool` (point) | blue `(0.55, 0.75, 1)`, 120, range 40, no shadows, front-left | Lifts shadow sides |
| `RimLight` (directional) | magenta `(1, .4, .85)`, 1.3, from behind/above | Edge separation |

No ground/shadow catcher — shadows land ship-on-ship only. Skybox
`SpaceSky.mat` (dark slate, exposure 0.35) is invisible (camera clears solid
colour) but drives ambient/reflection probes, giving PBR metals deep-blue
space reflections.

## Materials

`MaterialFactory` is the only doorway for runtime materials:

- `Emissive(color, intensity, smoothness)` — URP Lit, emission set; bullets,
  bombs, stars, debris, pickup cores, eyes. Cached by colour+intensity.
- `Fresnel(...)` — custom `Custom/NeonFresnel` shader (`Assets/Shaders/NeonFresnel.shader`);
  player hull/invader bodies. Falls back to `Emissive` if missing.
- `Plain(color)` — near-zero-emission Lit for dark parts.
- `Part(...)` — primitive with collider destroyed (manual AABB gameplay),
  parented/scaled. `ConePart` — procedural cone (no Unity primitive exists).

Both caches validate with Unity's overloaded null check and evict stale
entries — required because domain reload is disabled, so statics survive
play sessions holding destroyed materials (the flat-cyan bug).

**NeonFresnel:** hand-written URP HLSL (diffuse + Blinn specular + SH ambient
+ emission = base term + `(1−N·V)^rimPower` rim), inverse-transpose normals
for non-uniform scales, deliberately no shadow pass (capitals keep URP Lit).
Rim ≈ 0 on flat fronts; reads on curved parts.

## Background and effects

`Starfield`: 3 parallax layers (far 70 @ z 10–12, mid 70 @ 6.5–9.5, near 45
streaks @ 3–5.5), speed scaled by wave (≤×1.6), plus 3 Kenney planet sprites
(z 9/10.5/11.5) that swap to a random pool texture on wrap
(`Resources.LoadAll<Texture2D>("Planets")`). Planets never rotate (shading is
baked in).

- **Explosions** (`ExplosionEffect`): pooled Kenney layers (flash/sparks/
  smoke/ring via `Custom/FxUnlit`, HDR-tinted) over 12-cube voxel debris, at
  z = −0.6.
- **Muzzle/trails:** pooled `FxPuff` emitters (`muzzle_*` per volley;
  `trace_*`/`flame_*` behind Neutron Orb and Missiles).
- **Lightning:** per-frame jittered `LineRenderer` (halo + forks), z = −0.6,
  HDR colour `(1.4, 1.7, 2.4)`, 0.18s.
- **Laser:** `BeamEffect` halo + core lines, jittered, shown while held.

## Asset pipeline

**Never commit a raw pack.** Packs stay in gitignored folders under
`Assets/`; only prepared derivatives under `Assets/Resources/` are committed,
and code falls back to primitive models when a pack is absent. Recipe (used
for Jackpot ships incl. capitals, Kenney planets/particles):

1. **Canonical copy:** grep the prefab's GUID references to find which
   duplicate FBX/material folder is actually used; delete the rest.
2. **Textures:** downscale only the maps the material references (by GUID in
   the `.mat`) to 1024² PNG; copy each original `.meta` importer settings
   onto the new file (new GUID preserved).
3. **Materials:** Built-in Standard → URP Lit copies (`_MainTex→_BaseMap`,
   `_MetallicGlossMap`, `_BumpMap`, `_EmissionMap`, `_OcclusionMap`).
   Jackpot ships were already URP.
4. **Normalize:** bake orientation (enemies dorsal-to-camera, nose-down —
   verify per pack by screenshot), scale by rendered bounds width to role
   size, recenter so bounds centre = origin, hide landing gear.
5. **Save** under `Assets/Resources/Ships/` (capital mats in `Ships/Materials/`).
   Run the one-off prep script via menu item, then delete it.
6. **Runtime:** load by Resources path, validate non-null mesh, fall back to
   primitives if absent.

Pack inventory (details + links: `Assets/Models/ASSET_SHOPPING_LIST.md`):

| Pack | Status | Used for |
|---|---|---|
| JackpotAssets FreeShipPack | Local, gitignored | Formation skins + Ironhold carrier, Meridian/Sovereign motherships in `Resources/Ships/` |
| Sparrow_Fighter (Ebal) | Orange mesh only, gitignored, pack pruned | Player ship in `Resources/Ships/` |
| Kenney Planets (CC0) | 10 PNGs in `Resources/Planets/` | Background planets |
| Kenney Particle Pack (CC0) | 15-sprite subset in `Resources/FX/` | Explosion/muzzle/trail/halo sprites |
| Kenney Sci-Fi Sounds (CC0) | 31 clips in `Resources/Audio/SFX/` | SFX variant pools |
| Dropship R35 / F3 Corvette | Retired, removed | Former bosses, replaced by Jackpot capitals |
| Kenney Space Kit (CC0) | In `Downloads/`, not imported | Unused future candidate |
