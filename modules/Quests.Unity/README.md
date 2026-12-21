# Quests.Unity — UPM adapter module (Unity 7 CoreCLR profile)

UPM adapter for the engine-independent Quests runtime (owner-approved 2026-12-18 batch 10
override; the base `HereticalSolutions.Quests` landed in this batch at `modules/Quests/`). This
module holds the UPM **source** package in the standard module layout:

```text
modules/Quests.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.quests.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── Runtime/               # asmdef + the two ported sources (pinned GUIDs)
        └── LICENSE.md, README.md
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package payload.

## Provenance

- Source: `Assets/Scripts/Framework/Quests.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only); the two `.cs` files and their
  `.meta` files land byte-identical (see `migration.json`, source/target hashes moved 0). The
  two source subfolder `.meta` files (pinned GUIDs) are preserved under `Runtime/`.
- The pin carries **no** `.asmdef` for `Quests.Unity`; the assembly definition
  `Heretical.Quests.Unity.CoreCLR` is authored fresh per the D-095 convention with
  `overrideReferences` + `precompiledReferences` to the five projected dependency DLLs
  (`HereticalSolutions.Quests`, `HereticalSolutions.Repositories.Interfaces`,
  `HereticalSolutions.Repositories`, `HereticalSolutions.Logging.Interfaces`,
  `HereticalSolutions.Logging`).
- The agnostic core is **not** vendored. The consuming project installs the
  `HereticalSolutions.Quests` NuGet package (`0.1.0-alpha.1`, net10.0) at the project level
  **first** (its declared dependencies pull the repository/logging/MVVM contracts and
  implementations), then installs this adapter; the bare `precompiledReferences` resolve through
  the generated `ReferencePath` bridge (`eng/unity-nuget-reference-path.py`,
  `docs/migration/upm-distribution.md` §9, D-105 Option C).
- UPM dependency: `com.hereticalsolutions.logging.unity.coreclr` (`0.1.0-alpha.1`) —
  `UnityQuestsFactory` builds its logger through `LoggerFactoryUnity` (the Logging adapter's
  Unity logger factory). Declared in `package.json` and referenced by the asmdef
  (`Heretical.Logging.Unity.CoreCLR`), matching the `Physics.Jolt.Unity` precedent.

## Verification status

- Local structural verification only (Unity MCP not available in the batch-10 worker
  environment): package layout, GUID scheme, byte-identical port, and JSON validity were
  checked locally; `eng/verify-unity-packaging.sh` (UPM dependency-packaging tool tests) run.
- **PENDING OWNER (Unity-side):** install `HereticalSolutions.Quests` + this adapter into the
  Unity 7000.0 CoreCLR project, run the `ReferencePath` bridge generator, recompile, and confirm
  the adapter assembly builds and the quest managers behave in Play Mode. No Unity compile was
  performed by the migration worker; nothing here claims editor/player validation.

## Scope notes

- `QuestsSettings` (`CreateAssetMenu` ScriptableObject) ships the quest prototype database
  (`QuestDescriptor[]`) as a Unity asset; `UnityQuestsFactory` wires the base factories, the
  repositories, and the Unity logger into `ActiveQuestsManager`/`ActiveQuestObjectivesManager`.
- No Editor assembly and no EditMode tests in this landing (tests pending the owner-gated Unity
  verification; a Git/registry-installed package's EditMode tests compile only when the package
  is listed under `testables` in the consuming project's `Packages/manifest.json`).
- No NuGet package and no release-manifest entry: UPM adapter modules are not part of the
  coordinated NuGet release manifest.