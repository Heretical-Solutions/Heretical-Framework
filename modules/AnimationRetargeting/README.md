# HereticalSolutions.AnimationRetargeting

Engine-independent skeletal animation retargeting for the Heretical Framework: maps a
source skeleton's animation clips onto a differently-proportioned target skeleton with
automatic bone mapping, a deterministic correction pass pipeline, bone layers with
additive baking, batch baking with validation reports, and JSON/YAML configuration
round-trips. Everything is computed non-destructively — sampling and rest-pose capture
never modify source assets.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.AnimationRetargeting.Interfaces` | The six retargeting contracts (`ISkeletonFactory`, `IBoneMapper`, `IPass`, `IPassPipeline`, `ILocatorResolver`, `IAnimationSampler`) and the data model their signatures consume: the skeleton/pose/track core (`SkeletonModel`, `BoneDefinition`, `BonePose`, `BoneRole`, `PoseState`, `SampledTrack`), the mapping surface (`BoneMappingProfile`, `BoneMappingEntry`, `ChainMapping`, `MappingValidationReport`, `RootMotionSettings`, `EChainSolver`, `EMappingConfidence`, `ERootMotionMode`), the pass surface (`PassContext`, `PassMetric`, `PassMetrics`), the retarget surface (`RetargetContext`, `RetargetSettings`), and the locator surface (`LocatorDefinition`, `LocatorTrack`). Landed separately as `modules/AnimationRetargeting.Interfaces` (owner decision 2026-12-17). |
| `HereticalSolutions.AnimationRetargeting` | The implementation: `SkeletonFactory`, `BoneMapper`, `PoseRetargeter`, `RestAlignmentCalibrator`, the pass pipeline (`PassPipeline` plus `FkTransferPass`, `ChainFillPass`, `TwistBoneFollowPass`, `LocatorCorrectionPass`, `GripAlignmentPass`, `FootPlantPass`, `LayerMaskPass`, `CurveBuildPass`, and their configs), `SampledTrackConverter`, `PoseDrivenLocatorResolver`, `LocatorSet`, layers (`BoneLayer`, `BoneLayerSet`, `AdditiveBake`, `ClipSnapshot`, `TrajectoryEditOps`), baking/validation (`BatchBaker`, `BatchBakeRequest`, `RetargetValidationReport`), and the serialization DTOs plus `RetargetingSerializer` (JSON and YAML). |
| `HereticalSolutions.AnimationRetargeting.DI` | `AnimationRetargetingBinder`, an optional binder that registers the skeleton factory and bone mapper as singletons and the locator resolver and pass pipeline as factories. Landed separately as `modules/AnimationRetargeting.DI`. |

All packages target `net10.0` and are MIT-licensed. `HereticalSolutions.AnimationRetargeting`
consumes `HereticalSolutions.Animation.Interfaces`, `HereticalSolutions.Animation`,
`HereticalSolutions.AnimationRetargeting.Interfaces`, `HereticalSolutions.Math`,
`HereticalSolutions.IK.Interfaces`, and `HereticalSolutions.IK`, and the YAML wire format
consumes YamlDotNet (exact-pinned `18.1.1`); the JSON wire format uses the in-box
System.Text.Json. The module's contracts and the data model their signatures speak in
ship in `HereticalSolutions.AnimationRetargeting.Interfaces`; this package provides the
algorithms, the pass implementations, the baking, and the serializer.

## Example

Build two skeletons and auto-map between them:

```csharp
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Skeleton;

var factory = new SkeletonFactory();
SkeletonModel source = factory.Create(new[]
{
    new BoneDefinition { Id = "Hips",  ParentIndex = -1, RetargetEnabled = true },
    new BoneDefinition { Id = "Spine", ParentIndex = 0,  RetargetEnabled = true },
}, "Hips");
SkeletonModel target = factory.Create(new[]
{
    new BoneDefinition { Id = "pelvis", ParentIndex = -1, RetargetEnabled = true },
    new BoneDefinition { Id = "chest",  ParentIndex = 0,  RetargetEnabled = true },
}, "pelvis");

BoneMappingProfile profile = new BoneMapper().AutoMap(source, target);
MappingValidationReport report = new BoneMapper().Validate(source, target, profile);
```

Retarget one frame of a sampled source track onto a target pose:

```csharp
using HereticalSolutions.AnimationRetargeting.Retargeting;

RetargetContext context = new RetargetContext
{
    Source = source,
    SourcePose = sourcePose,
    Target = target,
    TargetPose = targetPose,
    Mapping = profile,
    Settings = new RetargetSettings(),
};
new PoseRetargeter().RetargetFrame(context);
```

Configuration round-trips through the primitive-field DTOs:

```csharp
using HereticalSolutions.AnimationRetargeting.Serialization;

string json = RetargetingSerializer.ToJson(profile);
if (RetargetingSerializer.TryFromJson(json, out BoneMappingProfile restored))
{
    // restored carries the same entries, root motion, and hips scale
}
```

See the XML documentation for the pass pipeline ordering, root motion modes, locator
correction windows, and the validation report model.

## License

MIT — see [LICENSE](../../../../LICENSE).