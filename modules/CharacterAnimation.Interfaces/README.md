# HereticalSolutions.CharacterAnimation.Interfaces

The unified character-animation contract for Heretical Framework: one per-frame
seam that composes the framework's three animation capabilities — skeletal clip
playback (Ozz-backed), constraint/retargeting passes (AnimationRetargeting), and
runtime IK solving (IK solvers) — into a single coherent pipeline over one
skeleton.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.CharacterAnimation.Interfaces` | `ICharacterAnimator` (the unified per-frame contract: skeletal sample → constraint passes → runtime IK → final pose) and `CharacterIkTarget` (the runtime IK target carrier: bone chain, world-space goal, solver selection, blend weight, enable flag). |

The contract depends only on `HereticalSolutions.AnimationRetargeting.Interfaces`
(which transitively carries `HereticalSolutions.IK.Interfaces` and
`HereticalSolutions.Math`): the skeleton/pose/track models, the
`IAnimationSampler` clip seam, and the `EChainSolver` selection all live there.
The implementation package `HereticalSolutions.CharacterAnimation` (module
`modules/CharacterAnimation`) references this package and adds the Ozz-backed
skeletal leg, the constraint-stage wiring, and the runtime IK stage.

## The unified pipeline

`ICharacterAnimator.Evaluate(time)` runs, per frame:

1. **Skeletal playback** — the `ClipSource` (`IAnimationSampler`; an Ozz-backed
   sampler in the implementation package) samples the clip into bone-local
   transforms.
2. **Constraint passes** — the configured AnimationRetargeting passes (foot
   plant, chain fill, grip alignment, locator correction, …) apply constraints
   over the sampled result.
3. **Runtime IK** — each enabled `CharacterIkTarget` solves its bone chain
   against a world-space goal (e.g. a foot target from a physics raycast).
4. **Final pose** — `Pose` holds the resulting bone-local and world transforms
   for the engine to skin.

The `SkeletonModel` is the shared representation across all three legs: the Ozz
bridge produces it, the retargeting passes map it, and the IK chains solve it.

## Example

```csharp
using HereticalSolutions.CharacterAnimation;
using HereticalSolutions.AnimationRetargeting.Skeleton;

// Constructed by the host over an Ozz-derived skeleton, an Ozz-backed clip
// source, a constraint pass pipeline, and an IK solver factory (see the
// implementation module). Each frame the engine sets foot goals from physics
// and evaluates:
animator.SetIkTarget(new CharacterIkTarget
{
    Label = "leftFoot",
    ChainBoneIds = new[] { "thigh_l", "shin_l", "foot_l" },
    GoalPosition = groundHitPosition,
    Solver = EChainSolver.Auto
});

animator.Evaluate(time);

Vector3[] worldPositions = animator.Pose.WorldPositions;
Quaternion[] worldRotations = animator.Pose.WorldRotations;
```

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/CharacterAnimation.Interfaces
```

Builds the contracts package, runs the contract-shape fixtures, packs and
inspects the package, and verifies the declared consumer closure.