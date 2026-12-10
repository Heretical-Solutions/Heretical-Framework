using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// The complete mutable state of an IK chain.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Single source of truth: parent-relative rotations plus bone lengths.
	/// World positions and world rotations are NOT stored here — they are
	/// derived from this state via the <c>ForwardKinematics</c> helper in the
	/// <c>HereticalSolutions.IK</c> implementation package.
	/// </para>
	/// <para>
	/// The bone axis convention is local +Z: a joint whose local rotation
	/// equals its rest rotation produces a bone pointing along the rest-pose
	/// forward direction.
	/// </para>
	/// <para>
	/// Arrays are shared by reference; the struct itself is a lightweight
	/// handle and is typically passed by <c>ref</c>.
	/// </para>
	/// </remarks>
	public struct IKChainState
	{
		/// <summary>
		/// World-space position of the chain root.
		/// </summary>
		public Vector3 RootPosition;

		/// <summary>
		/// World-space rotation of the chain root.
		/// </summary>
		public Quaternion RootRotation;

		/// <summary>
		/// Bind-pose local rotations (one per joint). Immutable during a solve;
		/// constraints are measured as deviations from these.
		/// </summary>
		public Quaternion[] RestLocalRotations;

		/// <summary>
		/// Current local rotations (one per joint). These are the degrees of
		/// freedom the solvers modify.
		/// </summary>
		public Quaternion[] LocalRotations;

		/// <summary>
		/// Bone lengths (one per joint). Must be non-negative.
		/// </summary>
		public float[] Lengths;

		/// <summary>
		/// Per-joint motion restrictions (one per joint).
		/// </summary>
		public IKJointConstraint[] Constraints;

		/// <summary>
		/// Optional: per-joint bone direction expressed in the joint's rest
		/// local frame (i.e. the normalized local offset of the child joint,
		/// captured at build time). When null or mismatched in length, all
		/// bones default to local +Z. Required for hierarchies whose rest
		/// bone offsets do not point along local +Z.
		/// </summary>
		public Vector3[] BoneDirectionsLocal;

		/// <summary>
		/// Number of joints in the chain.
		/// </summary>
		public int JointCount => LocalRotations?.Length ?? 0;

		/// <summary>
		/// True when all arrays exist and have matching lengths.
		/// </summary>
		public bool IsValid =>
			LocalRotations != null
			&& RestLocalRotations != null
			&& Lengths != null
			&& Constraints != null
			&& RestLocalRotations.Length == LocalRotations.Length
			&& Lengths.Length == LocalRotations.Length
			&& Constraints.Length == LocalRotations.Length;

		/// <summary>
		/// The bone direction of a joint in its rest local frame, or +Z when
		/// <see cref="BoneDirectionsLocal"/> is not populated.
		/// </summary>
		public Vector3 GetBoneDirection(int index)
		{
			if (BoneDirectionsLocal != null
				&& BoneDirectionsLocal.Length == JointCount)
			{
				return BoneDirectionsLocal[index];
			}

			return new Vector3(0f, 0f, 1f);
		}

		/// <summary>
		/// Sum of all bone lengths (the maximum reach of the chain).
		/// </summary>
		public float ComputeTotalLength()
		{
			float total = 0f;

			if (Lengths != null)
			{
				for (int i = 0; i < Lengths.Length; i++)
				{
					total += Lengths[i];
				}
			}

			return total;
		}
	}
}
