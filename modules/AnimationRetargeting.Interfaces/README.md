# HereticalSolutions.AnimationRetargeting.Interfaces

Contracts and the data model for the Heretical Framework Animation retargeting family:
the seams hosts and bridges bind to, plus the plain data types the contract signatures
speak in. The implementation package `HereticalSolutions.AnimationRetargeting`
references this package and provides the algorithms (bone mapper, retargeter, pass
pipeline, baking, serialization).

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.AnimationRetargeting.Interfaces` | The six retargeting contracts (`ISkeletonFactory`, `IBoneMapper`, `IPass`, `IPassPipeline`, `ILocatorResolver`, `IAnimationSampler`) and the data model their signatures consume: the skeleton/pose/track core (`SkeletonModel`, `BoneDefinition`, `BonePose`, `BoneRole`, `PoseState`, `SampledTrack`), the mapping surface (`BoneMappingProfile`, `BoneMappingEntry`, `ChainMapping`, `MappingValidationReport`, `RootMotionSettings`, `EChainSolver`, `EMappingConfidence`, `ERootMotionMode`), the pass surface (`PassContext`, `PassMetric`, `PassMetrics`), the retarget surface (`RetargetContext`, `RetargetSettings`), and the locator surface (`LocatorDefinition`, `LocatorTrack`). |

Target `net10.0`, MIT-licensed. The only dependency is `HereticalSolutions.IK.Interfaces`
(`PassContext` holds an `IKSolverFactory`); no Math, Animation, DI, or serialization
dependency — those stay with the implementation package.

## Why the contracts and the data model ship together

The retargeting contract signatures consume the family's data model (`SkeletonModel`,
`PoseState`, `SampledTrack`, `BoneMappingProfile`, `PassContext`, `RetargetContext`,
`LocatorDefinition`, `LocatorTrack`, …). Per the owner decision of 2026-12-17 (which
supersedes the earlier inline shape), the contracts are promoted into this package
together with exactly the data types their signatures reference — a bounded, movable
set of 26 files. All algorithms, the serializer, the pass implementations, and the
baking stay in `HereticalSolutions.AnimationRetargeting`. Type identity is preserved:
namespaces are byte-exact (`HereticalSolutions.AnimationRetargeting.*`), DI resolves
the contracts by type, and the serializer's wire format uses explicit `Kind` tags plus
enum ordinals (pinned by this package's contract tests). See the module dossier.

## License

MIT — see [LICENSE](../../../../LICENSE).