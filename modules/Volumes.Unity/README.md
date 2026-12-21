# Volumes.Unity — Unity UPM adapter (UPM module folder)

Module folder for the Unity UPM adapter package
`com.hereticalsolutions.volumes.unity.coreclr`, the Unity 7 CoreCLR profile of
the source `Volumes.Unity` family.

- Source: `Assets/Scripts/Framework/Volumes.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (branch `develop`): three `.cs`
  files imported (`Conversions.cs`, `VolumeInstanceBehaviour.cs`,
  `Gizmos/VolumeDebugDraw.cs`) with their pinned `.cs.meta` GUIDs retained
  byte-identical, plus the `Gizmos/` folder sidecar retained byte-identical.
  The engine-independent `Volumes` / `Volumes.Interfaces` core landed earlier
  as `modules/Volumes` and `modules/Volumes.Interfaces`; the core dossier
  explicitly excluded this Unity folder.
- Landed at `src/com.hereticalsolutions.volumes.unity.coreclr/` with
  `package.json`, `LICENSE.md`, `README.md`, a fresh `Runtime` asmdef
  (`Heretical.Volumes.Unity.CoreCLR`, Option-C: `overrideReferences: true`,
  three bare-DLL `precompiledReferences`, `references` empty) and authored
  `Tests/EditMode` fixtures (28 cases over a recording registry double — the
  source has no `Volumes.Unity` test folder at the pin). The source asmdef's
  `SpacePartitioningV2` (implementation) reference is dropped per
  declare-what-you-use (D-005): the bodies consume only `AABB3` from
  `SpacePartitioning.Interfaces`.
- Carries the documented D-015 `SpacePartitioningV2.AABB3` →
  `SpacePartitioning.AABB3` strip (one `using` line in `Conversions.cs`, two
  qualified names in `VolumeInstanceBehaviour.cs` and `VolumeDebugDraw.cs`)
  and D-049 completion of the missing public `///` docs (the six
  `VolumeConversions` methods and the `EShapeKind` enum + members).
- Unity-side verification (editor compile, EditMode run, ReferencePath bridge,
  consumer probe) is recorded as PENDING OWNER ACTION in the dossier
  (`docs/migration/modules/volumes-unity.md`); no Unity editor was launched in
  this assignment.
- Provenance: `migration.json` in this folder; import and verification via
  `eng/import-module.py` (source hashes at the pin, target hashes as landed).