# MSDF Unity Sample (Unity 7 CoreCLR)

The MsdfTextDemo demonstration for the Heretical Framework MSDF text stack, packaged as a Git-installable UPM source package.

## Contents

- **MsdfTextDemo.unity**: A demonstration scene showcasing world-space MSDF text rendering with a typing demo.
- **Runtime scripts**: Complete MSDF wrapper (MsdfText, MsdfTypingDemo, MsdfFontAsset, MsdfInput, MsdfTextLayout).
- **Shaders**: MSDF text shader (MSDF/Text).
- **Fonts**: Pre-baked Roboto-Regular font asset.

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Open `Samples/MsdfTextDemo.unity`.
3. Press Play to see the MSDF text demonstration.

## Dependencies

- Pure UnityEngine at runtime. No MsdfGenSharp dependency (font atlas baking is an editor-only concern).
- Unity.InputSystem (built-in package in Unity 7).

## License

MIT — see LICENSE.md.
