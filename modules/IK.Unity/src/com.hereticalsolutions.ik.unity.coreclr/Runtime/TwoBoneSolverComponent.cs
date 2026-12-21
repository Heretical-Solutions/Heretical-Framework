using UnityEngine;

namespace HereticalSolutions.IK.Unity
{
	/// <summary>
	/// Analytic two-bone IK solver component — exact constant-time solution
	/// for a chain of exactly two joints, with optional pole control.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Requires exactly two joints in the Chain list; with any other joint
	/// count the solve reports failure and leaves the chain unmodified. The
	/// interior-joint angle comes from the law of cosines. The Pole transform
	/// defines the bend plane; without a pole the bend plane follows the
	/// chain's current pose. Targets beyond the combined bone length are
	/// reached by laying both bones straight toward the target.
	/// </para>
	/// <para>
	/// The solve is analytic — a single pass with no iteration loop — so the
	/// Precision Max Iterations setting does not apply; Tolerance still gates
	/// the success report and <see cref="AIKSolverComponent.LastError"/> /
	/// <see cref="AIKSolverComponent.LastIterationCount"/> report the most
	/// recent solve. The rotation goal, when enabled in the Goal section, is
	/// applied after the positional solve; Weight blends the written-back
	/// transforms as usual.
	/// </para>
	/// </remarks>
	[AddComponentMenu("Heretical/IK/Two Bone Solver")]
	public class TwoBoneSolverComponent : AIKSolverComponent
	{
		protected override IIKSolver CreateSolver()
		{
			return new TwoBoneSolver();
		}
	}
}