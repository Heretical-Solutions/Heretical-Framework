# Physics Jolt Unity Sample (Unity 7 CoreCLR)

The JoltScene demonstration for the Heretical Framework Jolt physics stack, packaged as a Git-installable UPM source package.

## Contents

- **JoltScene.unity**: A demonstration scene showcasing rigid bodies, joints, character controller with driver, and test shooter.
- **Runtime scripts**: Complete Jolt wrapper (JoltBody, JoltWorld, joints, queries, sensor reporter, character controller, character driver, test helpers).

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Open `Samples/JoltScene.unity`.
3. Press Play to see the physics demonstration.

## Dependencies

- JoltPhysicsSharp 2.26.0 (MIT) — projected at build time via the Framework's dependency projection tool.
- Unity.InputSystem (built-in package in Unity 7).

## License

MIT — see LICENSE.md. JoltPhysicsSharp is MIT; see the third-party notices in the Framework repository.
