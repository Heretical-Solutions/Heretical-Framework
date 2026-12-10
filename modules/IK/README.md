# HereticalSolutions.IK

Engine-independent inverse kinematics for Heretical Framework: FABRIK, cyclic coordinate descent
(CCD), damped least squares (Levenberg-Marquardt), gradient descent, and an analytic two-bone
solver, over a shared chain state with per-joint hinge and ball-and-socket constraints, pole
hints, and an optional end-effector rotation goal. All vector/quaternion math is `System.Numerics`.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.IK.Interfaces` | The `IIKSolver`/`IKSolverFactory`/`IIKJointDescription` contracts, the mutable `IKChainState`, the `IKGoal` target, the `IKJointConstraint` restriction, the `IKSolveSettings`, and the `EJointConstraintType` enum. |
| `HereticalSolutions.IK` | The five solver implementations (`FabrikSolver`, `CcdSolver`, `DampedLeastSquaresSolver`, `GradientDescentSolver`, `TwoBoneSolver`) and the shared `ForwardKinematics`, `ConstraintProjection`, `IKRotationUtils`, and `RotationGoal` helpers. |
| `HereticalSolutions.IK.DI` | `DefaultIKSolverFactory`, which returns a fresh concrete solver per call, and `IKBinder`, an optional binder that registers it as the `IKSolverFactory` singleton. |

All packages target `net10.0`, are MIT-licensed, and depend only on other
Heretical Framework packages and the BCL. `HereticalSolutions.IK.Interfaces` and
`HereticalSolutions.IK` consume `HereticalSolutions.Math` for vector/quaternion helpers;
`HereticalSolutions.IK.DI` consumes the DI contracts.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.IK;

var chain = new IKChainState
{
    RootPosition = Vector3.Zero,
    RootRotation = Quaternion.Identity,
    RestLocalRotations = new Quaternion[3],
    LocalRotations = new Quaternion[3],
    Lengths = new[] { 1f, 1f, 1f },
    Constraints = new IKJointConstraint[3]
};

for (int i = 0; i < 3; i++)
{
    chain.RestLocalRotations[i] = Quaternion.Identity;
    chain.LocalRotations[i] = Quaternion.Identity;
    chain.Constraints[i] = IKJointConstraint.Free;
}

var goal = IKGoal.PositionOnly(new Vector3(0.5f, 0.5f, 1.5f));

new FabrikSolver().Solve(ref chain, goal, IKSolveSettings.Default);

Vector3 endEffector = ForwardKinematics.GetEndEffectorPosition(chain);
```

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/IK
```

Builds both target frameworks, runs the rehosted fixtures, inspects package/provenance, and
compiles isolated consumers with the exact declared closures (interfaces, implementation, and DI).

See the [module dossier](../../docs/migration/modules/ik.md).
