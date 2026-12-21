# HereticalSolutions.Audio.Drivers.OpenALSoft

OpenAL-Soft audio driver for Heretical Framework: the Silk.NET-backed `IAudioDriver`
implementation with spatial, HRTF, and device-enumeration capability facets, PCM16-uploading
buffers (8/16/24/32-bit PCM and float input converted to AL Mono16/Stereo16), transient
voices, and the listener pose binding.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Audio.Drivers.OpenALSoft` | `OpenALSoftDriver` (device/context lifecycle, buffer/source/voice factory, spatial + HRTF + device-enumeration facets), `OpenALSoftBuffer`, `OpenALSoftSource`, `OpenALSoftVoice`, `OpenALSoftListener`, and `OpenALSoftDriverRegistration` (namespace `HereticalSolutions.Audio.Drivers.OpenALSoft` unchanged). |

The package targets `net10.0`, allows unsafe blocks (the source asmdef sets
`allowUnsafeCode`), and is MIT-licensed.

## Dependencies

First-party:

- `HereticalSolutions.Audio.Interfaces` — `IAudioDriver`/`ISpatialAudioDriver`/`IHRTFDriver`/
  `IDeviceEnumerationDriver` capability contracts and the source/voice/listener/buffer types.
- `HereticalSolutions.Audio.Core` — `DriverCatalog` registration, `DecoderFactory` file
  decoding, and the `AudioException` error surface.
- `HereticalSolutions.Logging.Interfaces` — optional `ILogger` for driver diagnostics.

Third-party (exact-pinned via central package management):

- `Silk.NET.OpenAL` `[2.23.0]` — OpenAL/ALC bindings (same version family as the
  `Silk.NET.SDL` pin used by DearImGui). MIT; license text:
  `licenses/Silk.NET-2.23.0-LICENSE.txt`. The bindings package itself ships no native
  binaries.
- `Silk.NET.OpenAL.Soft.Native` `[1.23.1]` — the OpenAL Soft native binaries, packaged as
  NuGet `runtimes/` assets. LGPL-2.0-or-later (the package bundles no license file; the
  captured upstream text is `licenses/OpenALSoft-1.23.1-LICENSE.txt`). Zero transitive
  dependencies.

There is no DI binder: the source family declares none, so the module is binder-less (D-017).

## Native libraries

The driver P/Invokes OpenAL/ALC through `Silk.NET.OpenAL`; the native itself is supplied by
the `Silk.NET.OpenAL.Soft.Native` dependency's `runtimes/<rid>/native/` assets — the same
conveyance pattern as the SDL2 and SteamAudio drivers. The package itself carries no native
binary (module package policy forbids `runtimes/` payloads); consumers receive the natives
transitively for their runtime identifier:

| RID | Native file |
|---|---|
| `linux-arm`, `linux-arm64`, `linux-x64` | `libopenal.so` |
| `osx-arm64`, `osx-x64` | `libopenal.dylib` |
| `win-arm64`, `win-x64`, `win-x86` | `soft_oal.dll` |

Notes:

- **Android:** the driver's `Info.SupportedPlatforms` claims Android, but the natives
  package ships no `android-*` RID — Android consumers must host-provide the native.
- **System libraries take precedence on Linux:** where a system OpenAL Soft is installed,
  the binding resolves the system `libopenal.so.1` first; the conveyed asset is used where
  no system library exists.
- **Version skew:** the bindings were generated against OpenAL Soft 1.24.3 headers, while
  the conveyed natives are OpenAL Soft 1.23.1 (the newest the natives package ships).
  Smoke-tested on linux-x64: the bindings load and drive the conveyed 1.23.1 native
  (device, context, and extension probes succeed). Full cross-RID parity is recorded as a
  verification item in the module dossier.
- The driver degrades gracefully when no native or no audio device is present: `Initialize`
  catches the loader failure, logs it, and returns `false` (pinned by the test suite). With
  the natives conveyed, the source's `Info.IsBundled = true` claim is accurate for the RIDs
  above.

## Example

```csharp
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.Audio.Drivers.OpenALSoft;

// Register the driver with the catalog, then let the engine select it.
OpenALSoftDriverRegistration.Register();
var engine = new AudioEngine(new AudioSettings { PreferredDriverName = "OpenAL-Soft" });

// The OpenAL Soft native arrives through the declared dependency; initialize and play:
IBuffer buffer = /* decode via DecoderFactory or create directly */;
ISource source = /* driver.CreateSource(buffer) */;
IVoice voice = engine.Play(source);
```

## Scope

The imported source keeps its `HereticalSolutions.Audio.Drivers.OpenALSoft` namespace
(identities already version-suffix-free; no D-015 strip was needed) and all six files are
byte-identical to the pinned source. Streaming buffers, EFX, device hot-swap, and custom
SOFA HRTF loading are future work in the source and remain so here. The source's shared
`Audio.Tests` integration fixture is excluded; an adapted skip-clean integration fixture and
a headless guard suite replace it (see the module dossier).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Audio.Drivers.OpenALSoft
```

Builds the package and test project under locked restore, runs the authored tests, inspects
the package, and verifies provenance. Consumer-closure verification is deferred for this
module because its third-party dependencies are not resolvable from the local package feed
(the spec is in the dossier).

See the [module dossier](../../docs/migration/modules/audio-drivers-openalsoft.md) and
[verification evidence](../../docs/migration/modules/audio-drivers-openalsoft-verification.md).