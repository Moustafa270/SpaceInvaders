# History and Releases

One line per tag, newest first area at the bottom grouping is chronological.
Tags are annotated (`git tag -a`) and pushed with `main`.

| Tag | What landed |
|---|---|
| `v1.0-playable` | First complete game: classic marching 11×5 grid on a 3D-in-2D stage, shields, UFO, score/lives — all primitive models, built via Unity MCP |
| `v1.1-scrolling` | Scrolling background (parallax layers) + enemy squads descend in 7 formation patterns, replacing the static grid |
| `v1.2-no-shields` | Destructible shield walls removed entirely (generation, collisions, plowing) |
| `v1.3-planets` | Kenney planet sprites (CC0) as drifting parallax background planets, random texture per wrap — replacing the primitive sphere |
| `v1.4-carrier` | Dropship R35 (Asset Store, local-only) as multi-hit carrier elite launching dive minis; prep pipeline established (dedupe → downscale → URP convert → fallback) |
| `v1.4.1-replay-fix` | Restart-after-death freeze fixed (`IsAlive` restored in `ResetForNewGame`) |
| `v1.5-lighting` | Cinematic rig: ACES/bloom/vignette volume, key/fill/rim lights, SpaceSky reflections, custom fresnel shader for primitives |
| `v1.6-pickups` | Life/Weapon pickups from kills; rapid fan-volley shot levels 1–5, death resets level to 1 |
| `v1.7-weapons` | Typed weapons: Pulse rapid stream, Heavy big shells, Pierce lance — colour-coded pickups, unified level scaling |
| `v1.7.1-pickup-rates` | Pickup tuning: drop chance 10%→20%, weapon share 60%→75% |
| `v1.8-lightning` | Chain-lightning weapon replaces Heavy (hitscan chain with damage falloff, `LightningEffect`) |
| `v1.8-jackpot-ships` | Jackpot FreeShipPack ships per formation + Thresher player ship (auditioned, normalized, fallback-safe) |
| `v1.9-corvette` | F3 Corvette giant hostile capital ship crossing the top, 4 cycling colour variants, bomb spreads |
| `v1.9.1-corvette-drop` | Corvette kill guaranteed-drop fix |
| `v1.9.2-load-fix` | Capital preload + shader warmup + session prefab cache — kills the per-spawn freeze |
| `v1.10-flow` | Instant wave transitions (cosmetic banners), descent ×0.7, wave scaling softened |
| `v1.11-docs` | This documentation set (`docs/`) |

## Workflow conventions

- **Branch per feature/fix** off `main` (`feature/…`, `fix/…`, `docs/…`),
  logical commits inside (prep/art separate from gameplay where it helps),
  merge `--no-ff`, annotated tag, push branch + `main` + tag, delete branch.
- **Asset Store packs never enter git.** Pack folders are gitignored; only
  slim prepared derivatives (prefabs, converted materials, downscaled
  textures) under `Assets/Resources/` are committed, and code falls back to
  primitive models when the pack is absent. Binary assets otherwise ride
  Git LFS (see `.gitattributes`: FBX, images, audio).
- **`.meta` files commit with their assets** — GUIDs are load-bearing.
- **Docs ride along:** behaviour changes update the owning doc in the same
  merge (see [README.md](README.md#conventions)).
