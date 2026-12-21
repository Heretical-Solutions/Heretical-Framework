# com.hereticalsolutions.blackboardv2.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework BlackboardV2 stack.

- Ported from `Assets/Scripts/Framework/BlackboardV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (namespace normalised: `V2` stripped per D-015).
- Runtime assembly: `Heretical.BlackboardV2.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/BlackboardV2.Unity/src/com.hereticalsolutions.blackboardv2.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.blackboardv2.unity` and must not be installed
  together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Blackboard.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Blackboard` `0.1.0-alpha.1`

The asmdef `precompiledReferences` are bare `.dll` names resolved against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` section 9). `UnityEngine` is provided by the editor and
needs no reference.

## Contents

- `Runtime/`: `BlackboardBehaviour` (inspector-authored board: scalar entry materialization, optional parent-hierarchy scope inheritance, idempotent Initialize), `BlackboardCarrierSyncBehaviour` (shares entries between a carrier and its referenced carrier, withdrawing on reference change/removal), `BlackboardTriggerBehaviour` (latching all-conditions trigger driven by the board's change notifications), `IBlackboardCarrier`/`IBlackboardCarrierReference` (carrier contracts), `SerializedBlackboardEntry` (+ scalar parse extensions) and `SerializedBlackboardCondition` (key/comparison/expected-value evaluation via the merged comparer registry).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 6).

## License

MIT. See `LICENSE.md`.
