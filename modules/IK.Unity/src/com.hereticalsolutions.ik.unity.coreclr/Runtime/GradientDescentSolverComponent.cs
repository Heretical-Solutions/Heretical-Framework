using UnityEngine;

namespace HereticalSolutions.IK.Unity
{
	/// <summary>
	/// Gradient descent solver component — smooth, exploratory motion.
	/// </summary>
	[AddComponentMenu("Heretical/IK/Gradient Descent Solver")]
	public class GradientDescentSolverComponent : AIKSolverComponent
	{
		[Header("Gradient descent settings")]

		[SerializeField]
		private float learningRate = 1f;

		[SerializeField]
		private float momentumFactor = 0.5f;

		[SerializeField]
		private float maxStepDegrees = 45f;

		[SerializeField]
		private int lineSearchSteps = 6;

		protected override IIKSolver CreateSolver()
		{
			return new GradientDescentSolver
			{
				LearningRate = learningRate,
				MomentumFactor = momentumFactor,
				MaxStepDegrees = maxStepDegrees,
				LineSearchSteps = lineSearchSteps
			};
		}
	}
}
