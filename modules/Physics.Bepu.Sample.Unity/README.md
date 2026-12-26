# Physics.Bepu.Sample.Unity — UPM sample module (Unity 7 CoreCLR profile)

The BepuScene demonstration of the Bepu physics family, packaged as a Git-installable UPM
**source** package in the standard module layout:

```text
modules/Physics.Bepu.Sample.Unity/
├── migration.json                 # provenance: packaged files, authored files, exclusions
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.physics.bepu.sample.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Samples.meta
        ├── Samples/               # the demonstration scene
        │   └── BepuScene.unity
        └── Runtime/               # asmdef + the complete Bepu wrapper
            ├── Heretical.Physics.Bepu.Sample.Unity.CoreCLR.asmdef
            ├── BepuBody.cs, BepuWorld.cs, joints, queries, ...
            └── (16 runtime scripts)
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder itself. Unity's Package Manager resolves the package from the `package.json` at
that path.

## Contents

- **BepuScene.unity**: A demonstration scene showcasing rigid bodies, joints, character
  controller, and test shooter.
- **Runtime scripts**: Complete Bepu wrapper (BepuBody, BepuWorld, joints, queries, sensor
  reporter, character controller, test helpers) from the Unity 7 CoreCLR proof project.

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Open `Samples/BepuScene.unity`.
3. Press Play to see the physics demonstration.

## Dependencies

- BepuPhysics 2.5.0-beta.33 (Apache 2.0) — projected at build time via the Framework's
  dependency projection tool.
- Unity.InputSystem (built-in package in Unity 7).

## Provenance

The Bepu folder in the Unity 7 CoreCLR proof project is newer than the source repo
(D-106); this sample packages the CoreCLR Project's implementation directly. The source
revision `e095e8099479b0028f83e968934f43380af4cd0d` is recorded for reference.

## License

MIT — see LICENSE.md. BepuPhysics is Apache 2.0; see the third-party notices in the
Framework repository.
