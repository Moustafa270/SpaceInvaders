# History and Releases

Annotated tags, chronological (`git tag -a`, pushed with `main`).

| Tag | What landed |
|---|---|
| `v1.0-playable` | Complete game: 11×5 marching grid, shields, UFO, score/lives, primitive models |
| `v1.1-scrolling` | Parallax scrolling + 7 formation squads replace the static grid |
| `v1.2-no-shields` | Destructible shield walls removed entirely |
| `v1.3-planets` | Kenney planet sprites (CC0) as drifting background |
| `v1.4-carrier` | R35 carrier elite launching dive minis; asset-prep pipeline established |
| `v1.4.1-replay-fix` | Restart-after-death freeze fixed |
| `v1.5-lighting` | ACES/bloom/vignette, key/fill/rim lights, SpaceSky, fresnel shader |
| `v1.6-pickups` | Life/weapon pickups; shot levels 1–5, death resets level to 1 |
| `v1.7-weapons` | Typed weapons with unified level scaling |
| `v1.7.1-pickup-rates` | Drop chance 10%→20%, weapon share 60%→75% |
| `v1.8-lightning` | Chain-lightning hitscan weapon |
| `v1.8-jackpot-ships` | Jackpot ships per formation (fallback-safe) |
| `v1.9-corvette` | F3 Corvette capital crosser, 4 colour variants |
| `v1.9.1-corvette-drop` | Corvette guaranteed-drop fix |
| `v1.9.2-load-fix` | Capital preload + shader warmup + prefab cache (per-spawn freeze gone) |
| `v1.10-flow` | Instant wave transitions, descent ×0.7, softer wave scaling |
| `v1.11-docs` | This documentation set |

## Workflow

- Branch per feature/fix off `main` → logical commits → merge `--no-ff` →
  annotated tag → push branch + `main` + tag → delete branch.
- Asset Store packs never enter git (gitignored); only prepared derivatives
  under `Assets/Resources/` commit, with primitive fallback. Other binaries
  use Git LFS. `.meta` files always commit with their assets.
- Behaviour changes update the owning doc in the same merge ([README.md](README.md#conventions)).
