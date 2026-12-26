# WorldStreaming.Sample.Unity — UPM sample module (Unity 7 CoreCLR profile)

The Monorail world-streaming demonstration of the world-streaming family, packaged as a Git-installable UPM
**source** package in the standard module layout:

```text
modules/WorldStreaming.Sample.Unity/
├── migration.json                 # provenance: packaged files, authored files, exclusions
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.worldstreaming.sample.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Samples.meta
        ├── Samples/               # the demonstration scene
        │   └── Monorail.unity
        ├── Shaders.meta
        ├── Shaders/               # VertexColorUnlit shader
        │   └── VertexColorUnlit.shader
        ├── Assets.meta
        ├── Assets/
        │   ├── Raw/               # raw FBX source assets (109 files)
        │   └── Baked/             # pre-baked AP3 archives (10 files)
        ├── Runtime.meta
        ├── Runtime/               # asmdef + runtime scripts
        │   ├── Heretical.WorldStreaming.Sample.Unity.CoreCLR.asmdef
        │   ├── MonorailPipeline.cs, MonorailStreamingRig.cs, ...
        │   └── (16 runtime scripts)
        └── Editor.meta
            Editor/                # asmdef + editor scripts
                ├── Heretical.WorldStreaming.Sample.Unity.Editor.CoreCLR.asmdef
                ├── MonorailAssetGeneratorMenu.cs, MonorailStreamingMenu.cs
                └── (2 editor scripts)
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder itself. Unity's Package Manager resolves the package from the `package.json` at
that path.

## Contents

- **Monorail.unity**: A demonstration scene showcasing world-streaming with a procedural mini-city.
- **Runtime scripts**: Procedural mesh generation, FBX ASCII reader/writer, asset builders, level layout/plan/manifest composer, runtime streaming rig.
- **Editor scripts**: Menus for asset generation, tracking, baking, and scene building.
- **Assets**: Pre-baked AP3 archives, raw FBX source assets, VertexColorUnlit shader.

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Open `Samples/Monorail.unity`.
3. Press Play to see the world-streaming demonstration.

## Dependencies

- AssetPipeline.Unity (UPM) — projected at build time.
- WorldStreaming.Unity (UPM) — projected at build time.
- AssetPipeline.*, SpacePartitioning.*, WorldStreaming.* (NuGet) — consumed at project level first (Option-C).
- Unity.InputSystem (built-in package in Unity 7).

## Provenance

The monorail sample is from the source repo's `Assets/Games/Samples/World streaming monorail sample/` folder at pin `e095e8099479b0028f83e968934f43380af4cd0d`. Namespaces adapted: `AssetPipeline.V3.*` → `AssetPipeline.*`, `SpacePartitioningV2` → `SpacePartitioning` (D-015 generation-suffix strip).

## License

MIT — see LICENSE.md.
