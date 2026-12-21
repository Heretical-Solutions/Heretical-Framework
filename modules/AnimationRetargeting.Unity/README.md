# AnimationRetargeting.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the animation-retargeting workbench Unity adapter
(`Animation retargeting.Unity`) into a Git-installable UPM **source** package,
in the standard module layout:

```text
modules/AnimationRetargeting.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.animationretargeting.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 4 ported runtime sources (retained GUIDs)
        ├── Editor/                # editor asmdef + the 10 ported editor sources (retained GUIDs)
        └── Tests/EditMode/        # test asmdef + the 7 ported UnityLayer fixtures
                                   #   + the re-hosted RetargetTestRigs helper
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic cores are NOT vendored and NOT UPM dependencies. The consuming project installs the
framework NuGet packages at the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.AnimationRetargeting.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.AnimationRetargeting` `0.1.0-alpha.1`
- `HereticalSolutions.Animation.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Animation` `0.1.0-alpha.1`
- `HereticalSolutions.AnimationRetargeting.ImGui` `0.1.0-alpha.1` (PR-1 — the engine-free
  `IWorkbenchCommands` contract + `WorkbenchDraw`/`WorkbenchState` draw state)
- `HereticalSolutions.IK.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.IK` `0.1.0-alpha.1`
- `HereticalSolutions.IK.DI` `0.1.0-alpha.1`
- `HereticalSolutions.Math` `0.1.0-alpha.1`

(`HereticalSolutions.DI.Interfaces` flows in transitively through `HereticalSolutions.IK.DI`'s
NuGet closure; the adapter declares no direct binding to it — control-compile-verified.)

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105). Three UPM co-install dependencies are declared:
`com.hereticalsolutions.animation.unity.coreclr` (PR-2 — `UnityClipSink` + the editor bridges),
`com.hereticalsolutions.math.unity.coreclr` (the Unity <-> System.Numerics conversions), and
`com.hereticalsolutions.dearimgui.unity.coreclr` (the `AImGuiSDLEditorWindow` host +
`IImGuiWindowDrawable`). All authored asmdefs additionally reference `Heretical.Math.Unity.CoreCLR`
+ `Unity.Mathematics` per the D-111 extension-group completeness rule (the #241/#245/#286 lesson):
the shared-namespace `UnityConversions` + `MathematicsConversions` group's binding closure spans
`HereticalSolutions.Math.dll` (enforced — control-compile CS0012) and the Unity.Mathematics types.

## Provenance

- Source: `Assets/Scripts/Framework/Animation retargeting.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). 14 of the 16 `.cs` files land
  (4 runtime + 10 editor) with the recorded D-049 doc rewrites and per-file hashes in
  `migration.json`; the two empty Stage-1 scaffold markers (`AnimationRetargetingUnity.cs`,
  `Editor/AnimationRetargetingEditor.cs`) are dropped — no public API, and their
  "implementations land in later stages" comments are migration-stage text that is stale once
  the implementations land (PR-1 dropped the sibling `AnimationRetargetingImGui` marker; no
  sibling adapter ports placeholders).
- Tests: the 7 `Assets/Scripts/Framework/Animation retargeting.Tests/UnityLayer/` fixtures land
  as the package's EditMode test assembly (62 `[Test]` methods at the pin — the assignment brief
  cited 69; the pin is authoritative, the same brief-vs-pin off-by-one-per-fixture pattern PR-1
  recorded). Fixtures retain their pinned GUIDs; the redundant `#if UNITY_EDITOR` guards and the
  stale net8.0-twin header framing are stripped/rewritten (the EditMode asmdef is
  editor-only by construction). `CurveEditTests` consumes two `RetargetTestRigs` helpers from the
  engine-free core test suite (not a UPM assembly); the subset is re-hosted in the test assembly
  as an authored file.
- The 21 ported `.cs.meta` sidecars (4 runtime + 10 editor + 7 test fixtures) retain their
  pinned Unity-generated GUIDs byte-identical; authored files (asmdefs, the re-hosted test
  helper, package.json, LICENSE/READMEs, folder sidecars) use deterministic path-based GUIDs
  from the projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs verified
  unique across the product and the source pin.
- Naming (D-015): source assembly names `Heretical.AnimationRetargeting.Unity` /
  `...Unity.Editor` carry the landed `.CoreCLR` suffix; the source `Heretical.IKV2` /
  `Heretical.IKV2.DI` / `Heretical.DIV2.Interfaces` references map to the landed
  `HereticalSolutions.IK(.Interfaces/.DI)` assemblies (namespace remap `.IK.V2` → `.IK`,
  `.IK.V2.DI` → `.IK.DI` in `WorkbenchSession.cs`); zero V-residue at the landed tree.
- Batch context: PR-3 of the AnimationRetargeting Unity batch. PR-1
  (`modules/AnimationRetargeting.ImGui`, #285) and PR-2 (`modules/Animation.Unity`, #286) are
  merged on master (`52082abb`); this adapter consumes both — PR-1's `IWorkbenchCommands` /
  `WorkbenchDraw` / `WorkbenchState` contract and PR-2's `UnityClipSink`,
  `AnimationClipAssetWriter`, `RotationExportMode`, `AnimationModeSampler`, and
  `PlayableGraphSampler` bridges.

## Consumer install

Git URL against the public `Heretical-Framework` repository:

```text
https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/AnimationRetargeting.Unity/src/com.hereticalsolutions.animationretargeting.unity.coreclr
```

Unity 7000.0 CoreCLR editor; run `eng/unity-nuget-reference-path.py` in the consuming project
after installing the NuGet packages.

## Verification status

Implemented and locally validated at compile level (static checks + external MSBuild compiles
against the Unity 7000.0.0a23 reference assemblies + landed DLLs, incl. the D-111 control
compiles); no Unity editor run was performed by the migration worker. **Recorded finding:** the
ported bodies carry 20 call sites on `Object.GetInstanceID()` / `EditorUtility.InstanceIDToObject`
— obsolete-as-error in the a23 reference set (the source project targets 6000.0.45f1 where they
compile); the bodies ship byte-faithful and the owner's Unity 7 compile will surface the CS0619
errors, with the replacement path (`GetEntityId` / `EntityIdToObject`) and its own obsolete
int-bridge caveat recorded in `migration.json` (`targetApiDeprecationFinding`) pending an owner
decision. Pending owner actions: the Unity editor compile (the true validator of the asmdef
reference set), the CS0619 identity-API decision, the workbench-window/bake/preview smoke tests,
the EditMode test run, and the Git-URL consumer install. Details and the control-compile evidence
in `migration.json` and `docs/migration/modules/animationretargeting-unity.md`.