# Physics.Jolt.Sample.Unity — UPM sample module (Unity 7 CoreCLR profile)

The JoltScene demonstration of the Jolt physics family, packaged as a Git-installable UPM
**source** package in the standard module layout:

```text
modules/Physics.Jolt.Sample.Unity/
├── migration.json                 # provenance: packaged files, authored files, exclusions
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.physics.jolt.sample.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Samples.meta
        ├── Samples/               # the demonstration scene
        │   └── JoltScene.unity
        └── Runtime/               # asmdef + the complete Jolt wrapper
            ├── Heretical.Physics.Jolt.Sample.Unity.CoreCLR.asmdef
            ├── JoltBody.cs, JoltWorld.cs, joints, queries, ...
            └── (21 runtime scripts)
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder itself. Unity's Package Manager resolves the package from the `package.json` at
that path.

## Contents

- **JoltScene.unity**: A demonstration scene showcasing rigid bodies, joints, character
  controller with driver, and test shooter.
- **Runtime scripts**: Complete Jolt wrapper (JoltBody, JoltWorld, joints, queries, sensor
  reporter, character controller, character driver, test helpers) from the Unity 7 CoreCLR
  proof project.

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Open `Samples/JoltScene.unity`.
3. Press Play to see the physics demonstration.

## Dependencies

- JoltPhysicsSharp 2.26.0 (MIT) — projected at build time via the Framework's dependency
  projection tool.
- Unity.InputSystem (built-in package in Unity 7).

## Provenance

The Jolt folder in the Unity 7 CoreCLR proof project is newer than the source repo
(D-106); this sample packages the CoreCLR Project's implementation directly. The source
revision `e095e8099479b0028f83e968934f43380af4cd0d` is recorded for reference.

## License

MIT — see LICENSE.md. JoltPhysicsSharp is MIT; see the third-party notices in the
Framework repository.
