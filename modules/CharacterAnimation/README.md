# HereticalSolutions.CharacterAnimation

The unified character-animation implementation for Heretical Framework: the
orchestration layer that composes the framework's three animation capability
families — skeletal clip playback (Ozz), constraint/retargeting passes
(AnimationRetargeting), and runtime IK solving (IK solvers) — into one
`CharacterAnimator` pipeline over one shared `SkeletonModel`.

This is the implementation package for the contract in
[HereticalSolutions.CharacterAnimation.Interfaces](../CharacterAnimation.Interfaces)
(`ICharacterAnimator`, `CharacterIkTarget`).

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.CharacterAnimation` | `CharacterAnimator` (the unified per-frame pipeline: skeletal sample → constraint passes → runtime IK → final pose), `OzzSkeletonBridge` (ozz skeleton → shared `SkeletonModel` + joint↔bone mapping, the skeleton/skinning bridge), and `OzzClipSampler` (the Ozz-backed `IAnimationSampler` skeletal leg). |

First-party dependencies: `HereticalSolutions.CharacterAnimation.Interfaces`,
`HereticalSolutions.AnimationRetargeting` (+ `.Interfaces`), `HereticalSolutions.IK.Interfaces`,
`HereticalSolutions.Ozz`, and `HereticalSolutions.Math`. IK solvers are created
from an injected `IKSolverFactory` (the engine supplies
`HereticalSolutions.IK.DI.DefaultIKSolverFactory` or its own), so the runtime IK
leg is solver-agnostic.

## The unified pipeline

`CharacterAnimator.Evaluate(time)` runs, per frame:

1. **Skeletal** — the `ClipSource` (`IAnimationSampler`; an `OzzClipSampler` in
   production) samples the clip into the constraint stage's source pose.
2. **Constraint** — the source pose is copied into the target pose, the retarget
   world scratch is FK-refreshed (the constraint passes read it), and the
   configured `IPass` pipeline runs over the shared skeleton (source == target,
   identity mapping — the clip is already on the character's skeleton, so no FK
   retarget transfer is applied, which would otherwise pin non-hips translations
   to rest).
3. **Runtime IK** — each enabled `CharacterIkTarget` builds an `IKChainState`
   from the constrained pose (the same chain convention the AnimationRetargeting
   foot-plant/chain-fill passes use), solves it with the selected `IIKSolver`,
   and writes the solved joint rotations back, blended by the target's weight.
4. **Final pose** — `Pose` holds the resulting bone-local and world transforms
   for the engine to skin.

### Skeleton / skinning bridge

`OzzSkeletonBridge` converts an ozz skeleton (joint names, parent indices, rest
local transforms) into the framework's shared `SkeletonModel` plus the joint↔bone
index mapping. `OzzClipSampler` samples an ozz animation into bone-local
`BonePose`s through that mapping. The same `SkeletonModel` is what the
AnimationRetargeting passes map and the IK chains solve, and the engine skins the
resulting `PoseState`.

### Runtime IK foot-planting

The engine drives foot-plant targets from physics each frame: register a
`CharacterIkTarget` once (chain `[thigh, shin, foot]`), then mutate its
`GoalPosition` from a ground raycast and `Evaluate`. The IK stage solves the leg
chain so the foot lands on the dynamic ground; `Weight` blends the solve back
toward the constrained result.

## Example

```csharp
using HereticalSolutions.CharacterAnimation;
using HereticalSolutions.IK.DI;

OzzSkeletonBridge bridge = OzzSkeletonBridge.FromSkeleton(skeletonHandle);
using var sampler = new OzzClipSampler(animationHandle, bridge);

var animator = new CharacterAnimator(
    bridge.Skeleton,
    sampler,
    constraintPasses: myRetargetingPasses,   // IPass[] from AnimationRetargeting
    solverFactory: new DefaultIKSolverFactory());

var foot = new CharacterIkTarget
{
    Label = "leftFoot",
    ChainBoneIds = new[] { "thigh_l", "shin_l", "foot_l" },
    Solver = EChainSolver.Auto
};
animator.SetIkTarget(foot);

// Each frame: set the foot goal from physics, then evaluate.
foot.GoalPosition = groundRaycastHit;
animator.Evaluate(time);

Vector3[] world = animator.Pose.WorldPositions;      // skin from these
Quaternion[] rotation = animator.Pose.WorldRotations;
```

## Verification

Run from the repository root (the Ozz native library is not required — the tests
are headless):

```sh
python3 eng/verify-module.py modules/CharacterAnimation
```

Builds the implementation package, runs the headless integration fixtures
(skeletal → constraint → IK → final pose), and packs and inspects the package.
Like the other Ozz/YamlDotNet-consuming modules, it declares no packaged consumer
cases (the transitive `YamlDotNet` dependency is not a packable first-party
project); the contracts package
(`modules/CharacterAnimation.Interfaces`) carries the consumer-closure case.

## Native dependency note

`OzzClipSampler` P/Invokes the ozz C API (`ozz_c_r`). The package carries no
native payload (per the repository package-content policy); consumers deploy the
platform-appropriate ozz natives (`lib/ozz/0.16.0/runtimes/linux-x64/native/`)
where the host loads them. The headless tests exercise the managed composition
and validation seams without the native library.