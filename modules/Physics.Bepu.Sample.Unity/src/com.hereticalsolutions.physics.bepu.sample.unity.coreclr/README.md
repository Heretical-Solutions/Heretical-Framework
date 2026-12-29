# Physics Bepu Unity Sample (Unity 7 CoreCLR)

The BepuScene demonstration for the Heretical Framework Bepu physics stack, packaged as a Git-installable UPM source package.

## Contents

- **BepuScene.unity**: A demonstration scene showcasing rigid bodies, joints, character controller, and test shooter.
- **Runtime scripts**: Complete Bepu wrapper (BepuBody, BepuWorld, joints, queries, sensor reporter, character controller, test helpers).

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Open `Samples/BepuScene.unity`.
3. Press Play to see the physics demonstration.

## Dependencies

- BepuPhysics 2.5.0-beta.33 (Apache 2.0) — projected at build time via the Framework's dependency projection tool.
- Unity.InputSystem (built-in package in Unity 7).

## License

MIT — see LICENSE.md. BepuPhysics is Apache 2.0; see the third-party notices in the Framework repository.
