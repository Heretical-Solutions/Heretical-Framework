# HereticalSolutions.Audio.ControlBoard

Engine-independent audio control board implementation for the Heretical
Framework: the middleware façade that wraps an `AudioEngine` and routes voices
through a bus hierarchy.

## Package

- Package ID: `HereticalSolutions.Audio.ControlBoard`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime third-party dependencies: none
- License: MIT

| Type | Role |
|---|---|
| `ControlBoard` | Middleware façade: buses, events, RTPCs, states/switches, snapshots, music tracks, ducking, soundbanks, routing, and the per-frame `Update` pass. |
| `Bus` / `MasterBus` | Mixing bus hierarchy; effective volume is the product of the chain with central mute/solo coordination. |
| `AudioEvent` / `AudioEventInstance` | Named, parameter-driven triggers; RTPC-driven volume/pitch overrides; instance lifecycle tracked by the board. |
| `Rtpc` | Real-time parameter with clamped domain and optional normalized mapping curve. |
| `StateGroup` / `Switch` | Discrete state selectors and value-to-event maps. |
| `Snapshot` | Mixer-state capture/restore with optional linear blending ticked by the board. |
| `MusicTrack` / `MusicSegment` | Bar/beat-synced layered segments with transitions at bar boundaries. |
| `DuckRule` | Sidechain ducking with attack/release ramps applied through the routed-volume pass. |
| `VoiceManager` | Polyphony limit with oldest/lowest-priority/quietest/farthest stealing policies. |
| `ProceduralSource` | Oscillator/noise/ADSR PCM rendering uploaded to the active driver. |
| `Soundbank` | Reference-counted grouped buffer entries loaded through the engine buffer cache. |
| `AudioProfiler` | Aggregate stats, estimated bus peak levels, and active-voice info from routing. |

The contracts live in the separate module
[`modules/Audio.ControlBoard.Interfaces`](../Audio.ControlBoard.Interfaces/README.md);
the namespace `HereticalSolutions.Audio.ControlBoard` is shared between the two
packages, exactly as in the source.

## Dependencies

First-party only:

- `HereticalSolutions.Audio.ControlBoard.Interfaces` — the control-board
  contracts (source folder `Audio.ControlBoard.Abstractions`).
- `HereticalSolutions.Audio.Interfaces` — `ISource`, `IVoice`, `IBuffer`,
  `IAudioDriver`, enums and settings (source folder `Audio.Abstractions`).
- `HereticalSolutions.Audio.Core` — `AudioEngine`, `BufferCache`,
  `AudioException`, `AudioErrorCode` (source folder `Audio.Core`).

Otherwise BCL-only (`System`, `System.Collections.Generic`,
`System.Numerics`, `System.Linq`). Zero Unity coupling; the Unity adapter
folder (`Audio.ControlBoard.Unity`) is a separate future UPM candidate.

## Usage

```csharp
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.ControlBoard;
using HereticalSolutions.Audio.Core;

var engine = new AudioEngine(new AudioSettings());
using var board = new ControlBoard(engine);

var music = board.CreateBus("Music", null);
var sfx = board.CreateBus("SFX", music);
board.CreateDuckRule(music, sfx, amount: 0.5f);

var hit = board.CreateEvent("hit", sources);
hit.Bus = sfx;
hit.Play();

foreach (var rtpc in board.Rtpcs)
    rtpc.Value = EvaluatePerFrame(rtpc.Name);

board.Update(deltaTime); // engine tick, routing re-apply, ducking, music, snapshots
```

## Verification

Run from the product repository root (requires the parallel
`HereticalSolutions.Audio.Interfaces` and `HereticalSolutions.Audio.Core`
landings to have merged):

```sh
python3 eng/verify-module.py modules/Audio.ControlBoard
```

The command restores with lock files, builds both source packages, runs the
behavioral test suite, packs the library, inspects its contents and
provenance, and compiles a clean consumer against the packaged implementation.

## Related documents

- [Module dossier](../../docs/migration/modules/audio-controlboard.md)
- [Audio.ControlBoard.Interfaces contracts](../Audio.ControlBoard.Interfaces/README.md)