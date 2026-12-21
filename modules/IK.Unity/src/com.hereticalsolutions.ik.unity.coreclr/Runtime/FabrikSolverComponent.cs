using UnityEngine;

namespace HereticalSolutions.IK.Unity
{
	/// <summary>
	/// FABRIK solver component — the general-purpose default.
	/// </summary>
	[AddComponentMenu("Heretical/IK/FABRIK Solver")]
	public class FabrikSolverComponent : AIKSolverComponent
	{
		protected override IIKSolver CreateSolver()
		{
			return new FabrikSolver();
		}
	}
}
