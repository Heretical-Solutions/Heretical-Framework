# HereticalSolutions.Audio.ControlBoard.Interfaces

Engine-independent contracts for the Heretical Framework audio control board.

## Package

- Package ID: `HereticalSolutions.Audio.ControlBoard.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime third-party dependencies: none
- License: MIT

Contains the control-board façade contract (`IControlBoard`), the bus hierarchy
contracts (`IBus`, `IMasterBus`), audio event contracts (`IAudioEvent`,
`IAudioEventInstance`, `AudioEventArguments`), RTPC contracts (`IRtpc`), state
and switch contracts (`IStateGroup`, `ISwitch`), mixer snapshot contracts
(`ISnapshot`, `SnapshotBlend`), music contracts (`IMusicTrack`,
`IMusicSegment`), procedural-source generator contracts (`IProceduralSource`,
`IOscillator`, `INoiseGenerator`, `IEnvelopeGenerator`, `OscillatorType`,
`NoiseColor`), ducking contracts (`IDuckRule`), soundbank contracts
(`ISoundbank`), voice-management contracts (`IVoiceManager`,
`VoiceStealingPolicy`), profiler contracts (`IAudioProfiler`, `AudioStats`,
`VoiceInfo`), and the bus event args (`BusValueChangedEventArgs`).

The namespace `HereticalSolutions.Audio.ControlBoard` is preserved verbatim
from the source (no generation suffix existed). It does not contain the
control-board implementations, Unity integration (`Audio.ControlBoard.Unity`),
`.meta` files, or asmdefs.

## Dependencies

First-party only:

- `HereticalSolutions.Audio.Interfaces` — `ISource`, `IVoice`, `IBuffer`,
  `PlaybackMode`, `SpatialSettings`, `VoicePlaybackSettings`,
  `IExternalVoiceSource` (source folder `Audio.Abstractions`).
- `HereticalSolutions.Audio.Core` — `AudioEngine`, exposed by
  `IControlBoard.Engine` exactly as the source contract does (source folder
  `Audio.Core`).

Otherwise BCL-only (`System`, `System.Collections.Generic`,
`System.Numerics`).

## Usage

```csharp
using HereticalSolutions.Audio.ControlBoard;

public void Mix(IControlBoard board)
{
    var music = board.CreateBus("Music", null);
    var sfx = board.CreateBus("SFX", music);
    board.CreateDuckRule(music, sfx, amount: 0.5f);
}
```

## Verification

Run from the product repository root (requires the parallel
`HereticalSolutions.Audio.Interfaces` and `HereticalSolutions.Audio.Core`
landings to have merged):

```sh
python3 eng/verify-module.py modules/Audio.ControlBoard.Interfaces
```

The command restores with lock files, builds, runs contract tests, packs the
library, inspects its contents and provenance, and compiles a clean consumer
against the packaged contracts.

## Related documents

- [Module dossier](../../docs/migration/modules/audio-controlboard.md)
- [Audio.ControlBoard implementation](../Audio.ControlBoard/README.md)