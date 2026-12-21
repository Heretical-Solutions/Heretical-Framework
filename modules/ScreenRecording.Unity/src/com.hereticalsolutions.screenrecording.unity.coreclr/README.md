# com.hereticalsolutions.screenrecording.unity.coreclr

Unity 7 CoreCLR profile composition-root adapter for the Heretical Framework
screen recording stack — the landed `ScreenRecording.Unity` family: the
`ScreenRecorderBehaviour` MonoBehaviour, the `ScreenRecorderComposer` pipeline
composition root, and the assembly marker.

- Ported from `Assets/Scripts/Framework/ScreenRecordingV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` with the D-015 generation strip
  (namespace `HereticalSolutions.ScreenRecording.V2` →
  `HereticalSolutions.ScreenRecording`; marker identifier
  `ScreenRecordingV2UnityMarker` → `ScreenRecordingUnityMarker`) and the D-049
  consumer-facing doc cleanup. The `.cs.meta` sidecars keep their pinned
  Unity-generated GUIDs. See
  `docs/migration/modules/screenrecording-unity.md`.
- Runtime assembly: `Heretical.ScreenRecording.Unity.CoreCLR`
  (rootNamespace `HereticalSolutions.ScreenRecording`).
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/ScreenRecording.Unity/src/com.hereticalsolutions.screenrecording.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** UPM `dependencies` and vendors **no** DLLs. The
consuming project provides the framework contracts at the project level first,
then installs this adapter, and the assembly definition's
`precompiledReferences` resolve against the project-provided DLLs through the
generated `ReferencePath` bridge. See `docs/migration/upm-distribution.md` §9
and decision D-105.

Required project-level NuGet packages (installed by the consuming project
before this adapter):

- `HereticalSolutions.ScreenRecording.Interfaces` `0.1.0-alpha.1` (`net10.0`) —
  supplies `ICaptureSource`, `IAudioSource`, `IVideoFrame`, `IAudioBuffer`,
  `IMuxingEncoder`, `EncoderConfig`, `AudioEncoderConfig`, `RecordingMode`,
  `RecordingState`, `VideoCodec`, `AudioCodec`, `PixelFormat`,
  `AudioSourceKind`, `Resolution`, `TimeBase`, `RecordingResult`,
  `IRecordingConfiguration`, `IVideoSettings`, `IAudioSettings`,
  `IEncoderSettings`, `IRecordingStats`, `IScreenRecorder`.
- `HereticalSolutions.ScreenRecording` `0.1.0-alpha.1` (`net10.0`) — supplies
  `ScreenRecorder`, `FramePool`, `AudioBufferPool`, `PooledFrame`,
  `PooledAudioBuffer`, `RecordingClock`, `RecordingStats`, `BoundedQueue<T>`,
  `BoundedQueueOverflowPolicy`, `RecordingConfiguration`,
  `FrameProducerDelegate`, `FrameEncoderDelegate`.
- `HereticalSolutions.ScreenRecording.Encoder.FFmpeg` `0.1.0-alpha.1`
  (`net10.0`) — supplies `FFmpegVideoEncoder` (the muxing encoder the composer
  wires) and the FFmpeg environment/bootstrap types.

The assembly definition also references the sibling UPM sub-adapter assemblies
by their assembly names (they keep their source-generation assembly names):

- `Heretical.ScreenRecordingV2.Capture.Unity.CoreCLR` —
  `AsyncGpuReadbackCaptureSource` (package
  `com.hereticalsolutions.screenrecording.capture.unity.coreclr`).
- `Heretical.ScreenRecordingV2.Audio.Unity.CoreCLR` —
  `AudioRendererCaptureSource` (package
  `com.hereticalsolutions.screenrecording.audio.unity.coreclr`).

Co-install both sub-adapters at the consumer level (they are not declared as
UPM dependencies because UPM cannot resolve sibling embedded packages by
version here). `Unity.Collections.dll` is **not** referenced: the composer and
behaviour bodies use no Unity.Collections types (declare-what-you-use, D-005);
the capture sub-adapter declares it for its own readback interop.

After the project-level restore, run the consuming project's
`eng/unity-nuget-reference-path.py` generator so the bridge emits the matching
`ReferencePath` entries for the framework DLLs; Unity's asmdef converter then
resolves the bare references.

## Scope

The adapter ports the three `ScreenRecordingV2.Unity` files:

- `ScreenRecorderBehaviour` — the composition-root `MonoBehaviour`
  (`[AddComponentMenu("Screen Recording/Screen Recorder")]`): owns the composer,
  pumps the capture sources from the main thread (end-of-frame coroutine in
  PlayMode), and drives the async pipeline through coroutines (no
  fire-and-forget async-void). Serialized settings: output path, audio toggle,
  frame rate, resolution, codecs, quality/bitrate.
- `ScreenRecorderComposer` — the composition root for a real recording
  pipeline: wires an `AsyncGpuReadbackCaptureSource` (video) and, for
  `RecordingMode.VideoAudio`, an `AudioRendererCaptureSource`, over the shared
  `RecordingClock`, bounded frame/audio queues with drop-oldest backpressure,
  CFR pacing with frame duplication, and the `FFmpegVideoEncoder`
  (instantiated directly — the source composition hard-codes the FFmpeg
  encoder rather than composing through an `IMuxingEncoderFactory` seam; ported
  faithfully). `CreateDefault()` / `CreateWithAudio()` factory helpers build
  the standard source set.
- `ScreenRecordingUnityMarker` — the assembly marker (module name), landed with
  the D-015 identifier strip and D-049 consumer-facing doc; the source's
  campaign-stage constant is dropped (no consumer).

This adapter unblocks the parked main recorder adapter: the FFmpeg encoder
election landed 2026-12-20 (owner decision "migrate the V2 FFmpeg encoder + do
the election now"), so the composer's encoder dependency is now available as
`HereticalSolutions.ScreenRecording.Encoder.FFmpeg`.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode
tests compile only when the consuming project lists the package under
`"testables"` in `Packages/manifest.json`, and they require the Unity editor to
run. The engine-independent encoder core carries the headless test suite
(`modules/ScreenRecording.Encoder.FFmpeg/tests/`).

## License

MIT. See `LICENSE.md`. The FFmpeg natives this adapter drives are attachable
third-party binaries, not conveyed by this package — see the
`HereticalSolutions.ScreenRecording.Encoder.FFmpeg` module and
`licenses/FFmpeg-*` for the license election record.
