# WorldStreaming Unity Sample (Unity 7 CoreCLR)

The Monorail world-streaming demonstration for the Heretical Framework world-streaming stack, packaged as a Git-installable UPM source package.

## Contents

- **Monorail.unity**: A demonstration scene showcasing world-streaming with a procedural mini-city.
- **Runtime scripts**: Procedural mesh generation, FBX ASCII reader/writer, asset builders, level layout/plan/manifest composer, runtime streaming rig.
- **Editor scripts**: Menus for asset generation, tracking, baking, and scene building.
- **Assets**: Pre-baked AP3 archives, raw FBX source assets, VertexColorUnlit shader.

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Open `Samples/Monorail.unity`.
3. Press Play to see the world-streaming demonstration.

## Editor Menus

`Heretical/Samples/World Streaming Monorail/`:

- **Generate Raw FBX Assets** — builds all meshes and writes FBX 7200 ASCII files to `Assets/Raw/`.
- **Track Raw Folder** — registers `Assets/Raw/` as an AssetTracker root and scans it.
- **Bake Archives** — runs the AP3 pipeline per category into `Assets/Baked/`.
- **Bake Streaming Manifest** — slices the level into a 3-level HLOD pyramid and writes the manifest.
- **Build Scene** — assembles and saves `Scenes/Monorail.unity`.

## Dependencies

- AssetPipeline.Unity (UPM) — projected at build time.
- WorldStreaming.Unity (UPM) — projected at build time.
- AssetPipeline.*, SpacePartitioning.*, WorldStreaming.* (NuGet) — consumed at project level first (Option-C).
- Unity.InputSystem (built-in package in Unity 7).

## License

MIT — see LICENSE.md.
