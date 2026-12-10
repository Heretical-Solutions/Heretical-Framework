using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// The target an IK chain is solved toward.
	/// </summary>
	public struct IKGoal
	{
		/// <summary>
		/// World-space position the end effector should reach.
		/// </summary>
		public Vector3 Position;

		/// <summary>
		/// Whether an end-effector rotation goal is active.
		/// </summary>
		public bool HasRotationGoal;

		/// <summary>
		/// World-space rotation the end effector should adopt
		/// (only when <see cref="HasRotationGoal"/> is set).
		/// </summary>
		public Quaternion Rotation;

		/// <summary>
		/// Blend factor of the rotation goal, 0..1. Note that a high weight
		/// may trade off end-effector position accuracy on short chains.
		/// </summary>
		public float RotationWeight;

		/// <summary>
		/// Whether a pole (hint) position is active. Poles bias the posture
		/// of interior joints (e.g. elbow/knee direction) without changing
		/// the end-effector position.
		/// </summary>
		public bool HasPole;

		/// <summary>
		/// World-space pole position.
		/// </summary>
		public Vector3 PolePosition;

		/// <summary>
		/// Creates a position-only goal.
		/// </summary>
		public static IKGoal PositionOnly(Vector3 position)
		{
			return new IKGoal { Position = position };
		}

		/// <summary>
		/// Creates a position goal with an end-effector rotation goal.
		/// </summary>
		public static IKGoal PositionAndRotation(
			Vector3 position,
			Quaternion rotation,
			float rotationWeight = 1f)
		{
			return new IKGoal
			{
				Position = position,
				HasRotationGoal = true,
				Rotation = rotation,
				RotationWeight = NumericsHelpers.Saturate(rotationWeight)
			};
		}

		/// <summary>
		/// Creates a position goal with a pole hint.
		/// </summary>
		public static IKGoal PositionAndPole(Vector3 position, Vector3 polePosition)
		{
			return new IKGoal
			{
				Position = position,
				HasPole = true,
				PolePosition = polePosition
			};
		}
	}
}
