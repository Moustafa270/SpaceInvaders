# Rendering and Assets

Pipeline setup, lighting, materials/shaders, the background, and — most
importantly — the repeatable pipeline that turns downloaded asset packs into
in-game models without breaking fresh clones.

## Pipeline configuration

| Setting | Value | Where |
|---|---|---|
| Renderer | URP, quality **PC** (`PC_RPAsset`) | `Assets/Settings/` |
| Color space / grading | Linear, **HighDynamicRange** grading mode | PC RP asset |
| Shadows | Soft, distance 28, **2 cascades** | PC RP asset (tuned to scene depth) |
| Extra lights budget | 4 (key + fill + rim fit easily) | PC RP asset |
| MSAA | 1× (off) — watch aliasing on thin primitives | PC RP asset |
| Renderer features | **SSAO** (only feature) | `PC_Renderer` |
| Camera clear | Solid dark colour (space) | Main Camera |

The Mobile RP asset from the template is unused. Quality-level selection is
the editor's current level (PC) — builds inherit it.

## Post-processing (`GameVolumeProfile`, global Volume)

| Effect | Values | Purpose |
|---|---|---|
| Tonemapping | **ACES** | Film-like rolloff; expect to raise light intensities to compensate |
| Color Adjustments | contrast +8, saturation +5 | ACES desaturates; small lift back |
| Bloom | threshold 1.1, intensity 0.7, scatter 0.7 | Only HDR emissives (bullets/bombs/explosions/glow maps >1) bloom; planets and stars stay clean |
| Vignette | intensity 0.38, smoothness 0.85 | Cinematic frame |
| Film Grain | intensity 0.12 | Subtle texture (Thin type) |

Post-processing is enabled on the camera's `UniversalAdditionalCameraData`.
Sprites are unlit, so the grade applies to them only tonemapping-side — the
Kenney planets visibly mute under ACES, which is intended.

## Lighting rig

| Light | Type | Settings | Role |
|---|---|---|---|
| Directional Light | Directional | 2.6 intensity, warm `(1, .96, .9)`, soft shadows | Key light; models the PBR dropship/corvette self-shadowing |
| FillLight_Cool | Point | blue `(0.55, 0.75, 1)`, 120 intensity, range 40, no shadows, front-left | Lifts shadow sides |
| RimLight | Directional | magenta `(1, .4, .85)`, 1.3, from behind/above toward camera | Edge separation against black space |

There is still **no ground or shadow catcher** — shadows only land
ship-on-ship, which is why cascade/distance tuning vs. a "realistic" scene
is mostly about self-shadowing quality on the capital ships.

**Environment:** `Assets/Settings/SpaceSky.mat` (procedural sky, dark slate
tint `(0.05, 0.08, 0.16)`, exposure 0.35, near-black ground) is assigned as
the scene skybox. The camera clears solid colour, so the sky itself is
invisible — but ambient and reflection probes sample it, giving PBR metals
deep-blue space reflections instead of daylight.

## Materials and the fresnel shader

`MaterialFactory` is the single doorway for runtime materials:

- **`Emissive(color, intensity, smoothness)`** — URP Lit with `_BaseColor`
  and `_EmissionColor` set; used for bullets, bombs, stars, explosion
  debris, pickup cores, eyes. Cached by packed colour+intensity key.
- **`Fresnel(color, rimPower, emissionIntensity, rimIntensity)`** — the
  custom shader below; used for player hull and invader bodies. Falls back
  to `Emissive` if the shader is missing.
- **`Plain(color)`** — near-zero emission Lit for dark hardware parts.
- **`Part(...)`** creates a primitive, destroys its collider (gameplay uses
  manual AABB — stray physics objects must never exist), parents/scales it.
- **`ConePart`** builds a procedural cone mesh (Unity's `PrimitiveType`
  has no cone).

**Cache hazard:** both caches validate entries with Unity's overloaded null
check and evict stale ones. This editor runs with **domain reload disabled**
(Enter Play Mode options), so statics survive play sessions holding
*destroyed* material instances after exit — without the check, every second
play session renders with dead materials (the infamous flat-cyan frames).

### `Custom/NeonFresnel` shader (`Assets/Shaders/NeonFresnel.shader`)

Hand-written URP HLSL forward pass: main-light diffuse + Blinn specular
(F0 lerped by `_Metallic`) + spherical-harmonics ambient + emission, where
emission = `_Color × EmissionIntensity + RimColor × (1−N·V)^RimPower ×
RimIntensity`. Normals are transformed with `UNITY_MATRIX_I_M`
(inverse-transpose, correct for our non-uniformly scaled primitive parts).
It deliberately has **no shadow receiving/casting pass** — in this scene
nothing meaningful receives shadows except the PBR capital ships, which
keep full URP Lit. Rim colour defaults to the base colour lightened 35%
toward pale cyan. On flat box fronts the rim is near-zero by construction
(`N·V ≈ 1`); it reads on curved parts (heads, domes, cylinders).

## Background (`Starfield`)

Three parallax star layers stream down and wrap (re-randomizing x), speed
scaled by wave via `GameManager.ScrollSpeedFactor` (≤×1.6):

| Layer | Count | z | Speed | Look |
|---|---|---|---|---|
| Far | 70 | 10–12 | 0.45–0.65 | tiny dim dots |
| Mid | 70 | 6.5–9.5 | 1.1–1.7 | small dots |
| Near | 45 | 3–5.5 | 2.4–3.4 | vertical streaks (speed lines) |

Plus **3 Kenney planet sprites** on their own depth planes (z 9 / 10.5 /
11.5; diameters 1.9 / 3.2 / 1.2; speeds 0.65 / 0.45 / 0.35), tinted
`(0.82, 0.82, 0.88)` to sit behind the action. On wrap each planet swaps to
a random texture from the pool (no immediate repeat) — loaded once via
`Resources.LoadAll<Texture2D>("Planets")` and wrapped in runtime sprites.
They never rotate: their shading is baked into the artwork.

## Effects rendering

- **Explosions:** pooled layered bursts (`ExplosionEffect`): Kenney particle
  layers (flash core, sparks, smoke, shockwave ring via built-in
  `ParticleSystem` + `Custom/FxUnlit` shader, HDR-tinted so bloom glows)
  over the original voxel debris (12 cubes, gravity, shrink over 0.55s).
  All layers are emitted at z = −0.6 in front of the gameplay plane.
- **Muzzle flashes / trails:** pooled `FxPuff` one-shot emitters
  (`muzzle_*` sprites per volley; `trace_*`/`flame_*` ghosts behind the
  Neutron Orb and Missiles).
- **Lightning:** `LineRenderer` regenerated every frame with perpendicular
  jitter (segments every ~0.45u, envelope `sin(πt)`, ±0.16u), forced to
  z = −0.6 so it overlays ships, HDR colour `(1.4, 1.7, 2.4)` so it blooms
  through ACES — now with a wide halo line and forked branches. Lifetime
  0.18s per strike.
- **Laser:** `BeamEffect` — sustained halo + core `LineRenderer`s, jittered
  per frame, z = −0.6, shown only while the laser is held.

## Asset pipeline (how every downloaded pack enters the game)

The same recipe has been applied to the Jackpot ships (including the
Ironhold/Meridian/Sovereign capitals), Kenney planets, and Kenney particles.
(Earlier R35/F3 boss derivatives were retired in favour of the Jackpot
capitals; their source packs remain local library only.) **Never commit a raw pack.** Packs live in
gitignored folders under `Assets/` (Asset Store licensing); only slim
prepared derivatives under `Assets/Resources/` are committed.

```mermaid
flowchart LR
    SRC["Downloaded pack<br/>(gitignored)"] --> AUD["Audition<br/>temp-place + screenshot"]
    AUD --> PREP["Prep editor script<br/>strip scripts, convert mats,<br/>normalize, orient, recenter"]
    PREP --> RES["Assets/Resources/<br/>prefabs + materials"]
    SRC --> SMALL["Downscale textures<br/>(+ importer settings)"]
    SMALL --> PREP
    RES --> LOAD["Runtime Resources.Load<br/>+ mesh validation"]
    LOAD -->|missing on clone| FALL["Primitive fallback model"]
    LOAD -->|present| SHIP["In-game ship model"]
```

Step by step:

1. **Canonical copy:** packs often ship duplicates (two FBX copies, twin
   material folders). Grep the prefab's GUID references to find which copy
   is actually used; delete the rest.
2. **Textures:** identify the maps the material actually references (by GUID
   in the `.mat`, not by filename guessing), downscale those — and only
   those — to 1024² PNG, then copy each original `.meta`'s importer settings
   (colour space, normal-map type) onto the new file's meta, preserving the
   new GUID. Delete originals/unused variants. Typical result: 480 MB → 2.5 MB.
3. **Materials:** if the pack's shader is Built-in Standard (magenta under
   URP), build URP Lit copies mapping `_MainTex→_BaseMap`,
   `_MetallicGlossMap`, `_BumpMap`, `_EmissionMap`, `_OcclusionMap`.
   Jackpot ships turned out to be URP already and needed no conversion.
4. **Normalize:** bake the role orientation (enemies: dorsal-to-camera,
   nose-down — verified per-pack by screenshot trials, since every pack's
   local axes differ), scale by rendered **bounds width** to the role's
   target size, recenter children so bounds centre sits on the origin
   (gameplay code assumes pivot = visual centre), hide landing gear if any.
5. **Save** prepared prefabs + materials under `Assets/Resources/Ships/`
   (capital mats under `Ships/Materials/`). The one-off prep editor script
   is run via menu item and **deleted afterwards**.
6. **Runtime:** `Invader.TryBuildShipModel` / player equivalent load by
   Resources path, validate a non-null `MeshFilter.sharedMesh`, and fall
   back to the primitive-built model if the pack is absent. Capital-ship
   colour variants are separate materials swapped onto the one mesh.

### Pack inventory

| Pack | Status | Used for |
|---|---|---|
| Dropship R35 (Asset Store) | Retired; source removed in cleanup | Former carrier boss, replaced by Jackpot Ironhold |
| JackpotAssets FreeShipPack | Prepared locally, gitignored | Enemy formation skins + bosses: Ironhold carrier (bounds 1.52×3.75), Meridian/Sovereign motherships (pre-roll 1.77×5.00 / 1.98×5.00), all under `Resources/Ships/` |
| F3 Corvette (Asset Store) | Retired; source removed in cleanup | Former capital crosser, replaced by Meridian/Sovereign |
| Sparrow_Fighter (Ebal Studios) | Orange mesh only, gitignored (source pack pruned in cleanup) | Player ship; URP material/textures prepared under `Resources/Ships/` |
| Kenney Planets (CC0) | 10 PNGs committed in `Resources/Planets/` | Background planet sprites |
| Kenney Particle Pack (CC0) | 15-sprite used subset (trimmed in cleanup) committed in `Resources/FX/`; raw pack stays in `Downloads/` | Explosion layers, muzzle flashes, trails, halos; loaded via `FxTextures`, rendered with `Custom/FxUnlit` |
| Kenney Space Kit (CC0) | In `Downloads/`, **not imported** | Future candidate: flat-shaded craft_*/meteor/turret models |
| PolyAnarchy / SF_Fighter / USS-Virginia | Removed in cleanup | Were unused future candidates; deleted to free local disk |

Used-assets list (source links + in-repo link per asset): `Assets/Models/ASSET_SHOPPING_LIST.md`.
