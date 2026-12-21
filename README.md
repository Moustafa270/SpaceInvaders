# Space Invaders

3D-in-2D arcade shooter in Unity 6000.7 (URP): classic Space Invaders
movement and shooting on a flat plane, rendered with 3D models, cinematic
lighting, and endless waves with a carrier boss and capital mothership.

## Quick start

1. Install [Git LFS](https://git-lfs.com) and Unity **6000.7.0f1** (via Unity Hub).
2. Clone the repo — **don’t download the ZIP**: GitHub ZIPs don’t include LFS
   files, so textures/audio would arrive as pointer text. With LFS installed
   first, a normal clone pulls everything (65 files, ~10 MB):

   ```sh
   git clone https://github.com/forge34/SpaceInvaders.git
   ```

3. Open the project in Unity, open `Assets/Scenes/SampleScene.unity`, press **Play**.

That’s it — the game runs as-is. Full steps, optional model packs, and build
instructions: [Installation](docs/README.md#installation). Developer documentation: [`docs/`](docs/README.md).

## Optional: full ship models

Fresh clones fall back to primitive-built ships (by design — the model packs
are gitignored for licensing). Install
[Jackpot Sci-Fi Ship Pack](https://assetstore.unity.com/packages/3d/vehicles/space/jackpot-sci-fi-ship-pack-421608)
into `Assets/JackpotAssets/` and the enemy/boss models appear automatically.
Kenney planets, particles, and sounds are already committed and need no install.
