# MSDF.Sample.Unity — UPM sample module (Unity 7 CoreCLR profile)

The MsdfTextDemo demonstration of the MSDF text family, packaged as a Git-installable UPM
**source** package in the standard module layout:

```text
modules/MSDF.Sample.Unity/
├── migration.json                 # provenance: packaged files, authored files, exclusions
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.msdf.sample.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Samples.meta
        ├── Samples/               # the demonstration scene
        │   └── MsdfTextDemo.unity
        ├── Shaders.meta
        ├── Shaders/               # the MSDF text shader
        │   └── MsdfText.shader
        ├── Fonts.meta
        ├── Fonts/                 # pre-baked font asset
        │   └── Roboto-Regular.asset
        └── Runtime/               # asmdef + the complete MSDF wrapper
            ├── Heretical.MSDF.Sample.Unity.CoreCLR.asmdef
            ├── MsdfText.cs, MsdfTypingDemo.cs, MsdfFontAsset.cs, ...
            └── (5 runtime scripts)
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder itself. Unity's Package Manager resolves the package from the `package.json` at
that path.

## Contents

- **MsdfTextDemo.unity**: A demonstration scene showcasing world-space MSDF text rendering
  with a typing demo.
- **Runtime scripts**: Complete MSDF wrapper (MsdfText, MsdfTypingDemo, MsdfFontAsset,
  MsdfInput, MsdfTextLayout) from the Unity 7 CoreCLR proof project.
- **Shaders**: MSDF text shader (MSDF/Text).
- **Fonts**: Pre-baked Roboto-Regular font asset.

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Open `Samples/MsdfTextDemo.unity`.
3. Press Play to see the MSDF text demonstration.

## Dependencies

- Pure UnityEngine at runtime. No MsdfGenSharp dependency (font atlas baking is an
  editor-only concern).
- Unity.InputSystem (built-in package in Unity 7).

## Provenance

The Msdf folder in the Unity 7 CoreCLR proof project is newer than the source repo
(D-106); this sample packages the CoreCLR Project's implementation directly. The source
revision `e095e8099479b0028f83e968934f43380af4cd0d` is recorded for reference.

## License

MIT — see LICENSE.md.
