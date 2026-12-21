# com.hereticalsolutions.screenrecordingv2.audio.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework screen recording stack — the
`ScreenRecordingV2.Audio.Unity` sub-adapter: the `AudioRenderer` (final-mix) `IAudioSource`
capture source over the shared `RecordingClock` and pooled audio buffers.

- Ported from `Assets/Scripts/Framework/ScreenRecordingV2.Audio.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. Both `.cs` files land **byte-identical** to
  the pin (namespace `HereticalSolutions.ScreenRecording.V2.Audio` preserved as authored);
  the retained `.meta` files keep their pinned Unity-generated GUIDs.
- Runtime assembly: `Heretical.ScreenRecordingV2.Audio.Unity.CoreCLR`
  (rootNamespace `HereticalSolutions.ScreenRecording.V2.Audio`).
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile). The legacy
  Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.screenrecordingv2.audio.unity` and must not be installed together
  with this one.

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** UPM `dependencies` and vendors **no** DLLs. The consuming
project provides the framework contracts at the project level first, then installs this
adapter, and the assembly definition's `precompiledReferences` resolve against the
project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.ScreenRecording.Interfaces` `0.1.0-alpha.1` (`net10.0`) — supplies
  `IAudioSource`, `IMainThreadPumped`, `IAudioBuffer`, `IAudioSettings`, `AudioSourceKind`.
- `HereticalSolutions.ScreenRecording` `0.1.0-alpha.1` (`net10.0`) — supplies
  `AudioBufferPool`, `RecordingClock` (and `PooledAudioBuffer`, `TimeBase` transitively).

The assembly definition also lists `Unity.Collections.dll` (declare-what-you-use, D-005):
the source body uses `Unity.Collections.NativeArray<float>` / `Allocator.Temp` /
`AsReadOnly().AsReadOnlySpan()` for the `AudioRenderer.Render` interop. `Unity.Collections`
ships with the Unity `com.unity.collections` package (default in the Unity 6/7 manifests);
its resolution in the MSBuild pipeline is a **pending Unity-side verification** — if the
editor resolves the collection assemblies implicitly or differently, this entry is a
one-line asmdef edit at verification time.

After the project-level restore, run the consuming project's
`eng/unity-nuget-reference-path.py` generator so the bridge emits the matching
`ReferencePath` entries for the framework DLLs; Unity's asmdef converter then resolves the
bare references.

## Scope

The adapter ports the two `ScreenRecordingV2.Audio.Unity` files:

- `AudioRendererCaptureSource` — captures the application's final mixed audio (game audio)
  via Unity's `AudioRenderer`, producing timestamped `IAudioBuffer`s on the shared
  `RecordingClock`; main-thread pumped (`PumpMainThread`).
- `ScreenRecordingV2AudioMarker` — the source folder's assembly marker (module name + stage
  constants), landed byte-identical as authored.

`AudioRenderer` is a main-thread, per-frame API: the source is pumped from the main thread
by the composition layer (the future `ScreenRecordingV2.Unity` main adapter, blocked on the
dropped FFmpeg encoder — see the dossier). In EditMode with no audio running it produces no
buffers; the source reports `IsAvailable` accordingly.

## Relationship to the blocked main adapter

`ScreenRecordingV2.Unity` (the main recorder adapter that composes capture + audio +
encoder) is **blocked**: its encoder dependency (`ScreenRecordingV2.Encoder.FFmpeg`) was
dropped by the owner on 2026-12-18. This audio sub-adapter has no encoder dependency and
lands independently; the future main adapter will consume it through the
`HereticalSolutions.ScreenRecording.Interfaces` contracts.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run.

## License

MIT. See `LICENSE.md`.