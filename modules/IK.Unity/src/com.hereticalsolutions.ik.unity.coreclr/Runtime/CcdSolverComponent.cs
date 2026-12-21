using UnityEngine;

namespace HereticalSolutions.IK.Unity
{
	/// <summary>
	/// CCD solver component — cheap and robust, well suited to long chains.
	/// </summary>
	[AddComponentMenu("Heretical/IK/CCD Solver")]
	public class CcdSolverComponent : AIKSolverComponent
	{
		[Header("CCD settings")]

		[Tooltip("Maximum rotation applied to a single joint per sweep.")]
		[SerializeField]
		private float maxStepDegrees = 30f;

		[Tooltip("Optional per-joint weights (0..1, root first). " +
			"Leave empty for uniform.")]
		[SerializeField]
		private float[] jointWeights;

		protected override IIKSolver CreateSolver()
		{
			return new CcdSolver
			{
				MaxStepDegrees = maxStepDegrees,
				JointWeights = jointWeights
			};
		}
	}
}
