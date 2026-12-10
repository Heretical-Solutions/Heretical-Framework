using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// Motion restriction of a single joint, expressed in the joint's
	/// rest-pose local frame (the frame in which the bone points along +Z).
	/// Angles are in degrees and are measured relative to the rest pose.
	/// </summary>
	/// <remarks>
	/// <c>default(IKJointConstraint)</c> is an unconstrained joint
	/// (<see cref="EJointConstraintType.None"/>).
	/// </remarks>
	public struct IKJointConstraint
	{
		/// <summary>
		/// The kind of restriction.
		/// </summary>
		public EJointConstraintType Type;

		/// <summary>
		/// Hinge axis in rest-pose local space. Used by
		/// <see cref="EJointConstraintType.Hinge"/> only.
		/// </summary>
		public Vector3 Axis;

		/// <summary>
		/// Minimum hinge angle in degrees. Used by
		/// <see cref="EJointConstraintType.Hinge"/> only.
		/// </summary>
		public float MinAngle;

		/// <summary>
		/// Maximum hinge angle in degrees. Used by
		/// <see cref="EJointConstraintType.Hinge"/> only.
		/// </summary>
		public float MaxAngle;

		/// <summary>
		/// Maximum swing about the local X axis in degrees. Used by
		/// <see cref="EJointConstraintType.BallAndSocket"/> only.
		/// </summary>
		public float MaxSwingX;

		/// <summary>
		/// Maximum swing about the local Y axis in degrees. Used by
		/// <see cref="EJointConstraintType.BallAndSocket"/> only.
		/// </summary>
		public float MaxSwingY;

		/// <summary>
		/// Minimum twist about the bone axis in degrees. Used by
		/// <see cref="EJointConstraintType.BallAndSocket"/> only.
		/// </summary>
		public float MinTwist;

		/// <summary>
		/// Maximum twist about the bone axis in degrees. Used by
		/// <see cref="EJointConstraintType.BallAndSocket"/> only.
		/// </summary>
		public float MaxTwist;

		/// <summary>
		/// An unconstrained joint.
		/// </summary>
		public static IKJointConstraint Free =>
			new IKJointConstraint { Type = EJointConstraintType.None };

		/// <summary>
		/// Creates a hinge constraint.
		/// </summary>
		/// <param name="axis">Hinge axis in rest-pose local space.</param>
		/// <param name="minAngle">Minimum angle in degrees.</param>
		/// <param name="maxAngle">Maximum angle in degrees.</param>
		public static IKJointConstraint Hinge(
			Vector3 axis,
			float minAngle,
			float maxAngle)
		{
			return new IKJointConstraint
			{
				Type = EJointConstraintType.Hinge,
				Axis = axis,
				MinAngle = minAngle,
				MaxAngle = maxAngle
			};
		}

		/// <summary>
		/// Creates a ball-and-socket constraint.
		/// </summary>
		/// <param name="maxSwingX">Maximum swing about local X in degrees.</param>
		/// <param name="maxSwingY">Maximum swing about local Y in degrees.</param>
		/// <param name="minTwist">Minimum twist about the bone axis in degrees.</param>
		/// <param name="maxTwist">Maximum twist about the bone axis in degrees.</param>
		public static IKJointConstraint BallAndSocket(
			float maxSwingX,
			float maxSwingY,
			float minTwist,
			float maxTwist)
		{
			return new IKJointConstraint
			{
				Type = EJointConstraintType.BallAndSocket,
				MaxSwingX = maxSwingX,
				MaxSwingY = maxSwingY,
				MinTwist = minTwist,
				MaxTwist = maxTwist
			};
		}
	}
}
