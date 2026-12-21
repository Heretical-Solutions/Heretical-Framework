# com.hereticalsolutions.audio.controlboard.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework audio ControlBoard stack —
the core (ImGui-free) adapter of the audio ControlBoard Unity family.

- Ported from `Assets/Scripts/Framework/Audio.ControlBoard.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. Thirteen of the fourteen pinned sources
  land here; the Dear ImGui debug renderer (`ControlBoardDebugRenderer`) splits into the
  optional satellite package `com.hereticalsolutions.audio.controlboard.unity.imgui`
  (owner decision 2026-12-19) so this core adapter carries no DearImGui/ImGuiNET
  reference. Nine bodies land byte-identical to the pin; the four editor windows carry
  the D-015/D-049 menu-path strip (the generation segment removed from their
  `Tools/Heretical Solutions/...` menu paths — the exact source strings are recorded in
  `migration.json`). The retained `.meta` files keep their pinned
  Unity-generated GUIDs byte-identically. See
  `docs/migration/modules/audio-controlboard-unity.md`.
- Runtime assembly: `Heretical.Audio.ControlBoard.Unity.CoreCLR`; editor assembly:
  `Heretical.Audio.ControlBoard.Unity.Editor.CoreCLR`.
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** NuGet-backed UPM dependencies and vendors **no** DLLs. The
consuming project provides the framework packages at the project level first, then
installs this adapter, and the assembly definitions' `precompiledReferences` resolve
against the project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.Audio.Interfaces` `0.1.0-alpha.1` (`net10.0`) — `IAudioDriver`,
  `ISource`, `IListener`, `ISpatialAudioDriver`, `IBuffer`, `BufferFormat`,
  `PlaybackMode`, driver capabilities.
- `HereticalSolutions.Audio.Core` `0.1.0-alpha.1` (`net10.0`) — `AudioEngine`,
  `AudioSettings`, the driver catalog/selector.
- `HereticalSolutions.Audio.ControlBoard.Interfaces` `0.1.0-alpha.1` (`net10.0`) —
  `IControlBoard`, `IBus`, `IRtpc`, `ISnapshot`, `IAudioEvent`, `IAudioEventInstance`,
  `AudioEventArguments`, `SnapshotBlend`.
- `HereticalSolutions.Audio.ControlBoard` `0.1.0-alpha.1` (`net10.0`) — the
  `ControlBoard` middleware implementation the bootstrap instantiates.
- The seven drivers `HereticalSolutions.Audio.Drivers.Null`,
  `HereticalSolutions.Audio.Drivers.OpenALSoft`, `HereticalSolutions.Audio.Drivers.SDL2`,
  `HereticalSolutions.Audio.Drivers.MiniAudio`, `HereticalSolutions.Audio.Drivers.SoLoud`,
  `HereticalSolutions.Audio.Drivers.SteamAudio`,
  `HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen` — all `0.1.0-alpha.1`;
  `AudioBootstrap.RegisterBundledDrivers()` registers every bundled driver at startup
  (owner decision 2026-12-19: the registration stays all-or-nothing, not selectable).
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` (`net10.0`) — declared per the
  source asmdef's reference and carried by the `HereticalSolutions.Audio.Core`
  dependency closure; the adapter bodies bind no `ILogger` member directly.

Runtime `precompiledReferences`: the eleven DLLs above plus
`HereticalSolutions.Logging.Interfaces.dll`. Editor `precompiledReferences`: the four
ControlBoard-stack DLLs plus `HereticalSolutions.Logging.Interfaces.dll` (the source
editor asmdef's set, mapped to the landed assemblies with the legacy `Core` umbrella
dropped). After the project-level restore, run the consuming project's
`eng/unity-nuget-reference-path.py` generator so the bridge emits the matching
`ReferencePath` entries; Unity's asmdef converter then resolves the bare references.

**Driver native footprint (deployment note, not a provenance gap):** OpenAL-Soft needs a
host-provided OpenAL native (the driver degrades gracefully without one); the tracked
MiniAudio, SoLoud (Linux), and Resonance Audio natives are linux-x64-only builds
(`docs/migration/third-party-ledger.md` rows). SDL2 and Steam Audio natives arrive as
their packages' `runtimes` assets. The Null driver is native-free.

## Scope

The adapter ports thirteen `Audio.ControlBoard.Unity` files:

- `AudioBootstrap` — singleton entrypoint; registers all seven bundled drivers into the
  driver catalog on Awake, builds the `AudioEngine` + `ControlBoard`, and ticks the board.
- `AudioEventAsset`, `BusAsset`, `RtpcAsset`, `SnapshotAsset` (`Runtime/Assets/`) —
  Serializable assets that materialize into runtime events, buses, RTPCs, and snapshots
  on the board.
- `AudioListenerComponent`, `AudioSourceComponent` (`Runtime/Components/`) — MonoBehaviour
  drivers for the listener pose and event playback.
- `AudioClipConverter` — Unity `AudioClip` → interleaved PCM16 driver-buffer conversion.
- `Vector3Extensions` — `UnityEngine.Vector3` ↔ `System.Numerics.Vector3` conversions.
- Editor windows (`Tools/Heretical Solutions/Audio/...`): Control Board (live bus
  hierarchy), Event Tree (play/stop), RTPC Editor (live sliders), Snapshots
  (capture/restore).

The Dear ImGui debug renderer is **not** in this package — install
`com.hereticalsolutions.audio.controlboard.unity.imgui` for it.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests
compile only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run. The source pin
carries no tests inside this folder (the family's `Audio.ControlBoard.Tests/` and
`Audio.Tests/` folders are separate, already-landed candidates).

## License

MIT. See `LICENSE.md`.