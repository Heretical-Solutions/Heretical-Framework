# com.hereticalsolutions.screenrecordingv2.capture.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework screen recording stack — the
`ScreenRecordingV2.Capture.Unity` sub-adapter: the `AsyncGPUReadback` (asynchronous,
non-stalling) `ICaptureSource` video capture source over the shared `RecordingClock` and
pooled video frames.

- Ported from `Assets/Scripts/Framework/ScreenRecordingV2.Capture.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. Both `.cs` files land **byte-identical** to
  the pin (namespace `HereticalSolutions.ScreenRecording.V2.Capture` preserved as authored);
  the retained `.meta` files keep their pinned Unity-generated GUIDs.
- Runtime assembly: `Heretical.ScreenRecordingV2.Capture.Unity.CoreCLR`
  (rootNamespace `HereticalSolutions.ScreenRecording.V2.Capture`).
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile). The legacy
  Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.screenrecordingv2.capture.unity` and must not be installed
  together with this one.

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** UPM `dependencies` and vendors **no** DLLs. The consuming
project provides the framework contracts at the project level first, then installs this
adapter, and the assembly definition's `precompiledReferences` resolve against the
project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.ScreenRecording.Interfaces` `0.1.0-alpha.1` (`net10.0`) — supplies
  `ICaptureSource`, `IMainThreadPumped`, `IVideoFrame`, `IVideoSettings`,
  `CaptureSourceKind`, `PixelFormat`.
- `HereticalSolutions.ScreenRecording` `0.1.0-alpha.1` (`net10.0`) — supplies `FramePool`,
  `RecordingClock` (and `PooledFrame`, `TimeBase` transitively).

The assembly definition also lists `Unity.Collections.dll` (declare-what-you-use, D-005):
the source body uses `Unity.Collections.NativeArray<byte>` (the readback payload type;
`IsCreated`/`Length`/`CopyTo`) for the `AsyncGPUReadback` interop. `Unity.Collections`
ships with the Unity `com.unity.collections` package (default in the Unity 6/7 manifests);
its resolution in the MSBuild pipeline is a **pending Unity-side verification** — if the
editor resolves the collection assemblies implicitly or differently, this entry is a
one-line asmdef edit at verification time.

After the project-level restore, run the consuming project's
`eng/unity-nuget-reference-path.py` generator so the bridge emits the matching
`ReferencePath` entries for the framework DLLs; Unity's asmdef converter then resolves the
bare references.

## Scope

The adapter ports the two `ScreenRecordingV2.Capture.Unity` files:

- `AsyncGpuReadbackCaptureSource` — captures timestamped `IVideoFrame`s from a Unity
  `Camera` using `AsyncGPUReadback`: renders the frame into a private `RenderTexture`,
  issues an async readback, stamps the shared-clock timestamp at request time, completes
  the previous readback on the next pump, flips rows (Unity RT origin is bottom-left), and
  pushes pooled frames via `ICaptureSource.FrameReady`. Main-thread pumped
  (`PumpMainThread`); works in EditMode as well as PlayMode.
- `ScreenRecordingV2CaptureMarker` — the source folder's assembly marker (module name +
  stage constants), landed byte-identical as authored.

## Relationship to the blocked main adapter

`ScreenRecordingV2.Unity` (the main recorder adapter that composes capture + audio +
encoder) is **blocked**: its encoder dependency (`ScreenRecordingV2.Encoder.FFmpeg`) was
dropped by the owner on 2026-12-18. This capture sub-adapter has no encoder dependency and
lands independently; the future main adapter will consume it through the
`HereticalSolutions.ScreenRecording.Interfaces` contracts. The sibling
`ScreenRecordingV2.Audio.Unity` sub-adapter is a separate batch 10 assignment.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run.

## License

MIT. See `LICENSE.md`.