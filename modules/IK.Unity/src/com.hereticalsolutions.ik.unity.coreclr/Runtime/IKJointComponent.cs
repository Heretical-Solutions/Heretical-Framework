using UnityEngine;

using HereticalSolutions.Math.Unity;

using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace HereticalSolutions.IK.Unity
{
	/// <summary>
	/// Marks a transform as a bone in an IK chain and carries its
	/// constraint authoring data.
	/// </summary>
	/// <remarks>
	/// Bone length is derived from the distance to the next joint in the
	/// chain when <see cref="autoLength"/> is enabled; otherwise the
	/// explicit <see cref="length"/> value is used.
	/// </remarks>
	[AddComponentMenu("Heretical/IK/IK Joint")]
	public class IKJointComponent : MonoBehaviour
	{
		[Header("Bone")]

		[Tooltip("Derive bone length from the child joint's position. " +
			"Disable to set an explicit length.")]
		[SerializeField]
		private bool autoLength = true;

		[Tooltip("Explicit bone length (used when Auto Length is off).")]
		[SerializeField]
		private float length = 1f;

		[Tooltip("Bone direction in this joint's local space. Derived from " +
			"the child joint's offset for interior joints; this value is " +
			"used for the LAST joint in the chain (the tip), which has no " +
			"child to derive from.")]
		[SerializeField]
		private Vector3 boneDirection = Vector3.forward;

		[Header("Constraint")]

		[SerializeField]
		private EJointConstraintType constraintType = EJointConstraintType.None;

		[Header("Hinge")]

		[Tooltip("Hinge axis in rest-pose local space.")]
		[SerializeField]
		private Vector3 hingeAxis = Vector3.forward;

		[SerializeField]
		private float hingeMinAngle = -180f;

		[SerializeField]
		private float hingeMaxAngle = 180f;

		[Header("Ball and socket")]

		[SerializeField]
		private float maxSwingX = 180f;

		[SerializeField]
		private float maxSwingY = 180f;

		[SerializeField]
		private float minTwist = -180f;

		[SerializeField]
		private float maxTwist = 180f;

		public bool AutoLength
		{
			get => autoLength;
			set => autoLength = value;
		}

		public float Length
		{
			get => length;
			set => length = Mathf.Max(0f, value);
		}

		/// <summary>
		/// Bone direction in this joint's local space (normalized). Only
		/// used when this joint is the last in the chain.
		/// </summary>
		public Vector3 BoneDirection
		{
			get => boneDirection.sqrMagnitude > 1e-12f
				? boneDirection.normalized
				: Vector3.forward;
			set => boneDirection = value.sqrMagnitude > 1e-12f
				? value.normalized
				: Vector3.forward;
		}

		/// <summary>
		/// Builds the constraint struct from the serialized fields.
		/// </summary>
		public IKJointConstraint BuildConstraint()
		{
			switch (constraintType)
			{
				case EJointConstraintType.Hinge:

					return IKJointConstraint.Hinge(
						hingeAxis.ToNumerics(),
						hingeMinAngle,
						hingeMaxAngle);

				case EJointConstraintType.BallAndSocket:

					return IKJointConstraint.BallAndSocket(
						maxSwingX,
						maxSwingY,
						minTwist,
						maxTwist);

				default:

					return IKJointConstraint.Free;
			}
		}

		private void OnDrawGizmosSelected()
		{
			if (constraintType == EJointConstraintType.None)
			{
				return;
			}

			var previousColor = Gizmos.color;

			Gizmos.color = Color.cyan;

			Vector3 origin = transform.position;

			if (constraintType == EJointConstraintType.Hinge)
			{
				// Draw the hinge axis.
				Vector3 worldAxis =
					transform.rotation * hingeAxis.normalized;

				Gizmos.DrawLine(
					origin - worldAxis * 0.2f,
					origin + worldAxis * 0.2f);

				// Draw the allowed arc.
				DrawArc(
					origin,
					transform.rotation,
					hingeMinAngle,
					hingeMaxAngle,
					0.15f);
			}
			else if (constraintType == EJointConstraintType.BallAndSocket)
			{
				// Draw the swing cone as two elliptical arcs.
				DrawSwingArc(
					origin,
					transform.rotation,
					maxSwingX,
					true,
					0.15f);

				DrawSwingArc(
					origin,
					transform.rotation,
					maxSwingY,
					false,
					0.15f);
			}

			Gizmos.color = previousColor;
		}

		private void DrawArc(
			Vector3 origin,
			Quaternion restRotation,
			float minDeg,
			float maxDeg,
			float radius)
		{
			const int segments = 24;

			Vector3 previous = origin;

			for (int i = 0; i <= segments; i++)
			{
				float t = i / (float)segments;

				float angleDeg = Mathf.Lerp(minDeg, maxDeg, t);

				Vector3 dir =
					restRotation
					* (Quaternion.AngleAxis(angleDeg, hingeAxis.normalized)
						* Vector3.forward);

				Vector3 point = origin + dir * radius;

				if (i > 0)
				{
					Gizmos.DrawLine(previous, point);
				}

				previous = point;
			}
		}

		private void DrawSwingArc(
			Vector3 origin,
			Quaternion restRotation,
			float maxSwingDeg,
			bool aboutX,
			float radius)
		{
			const int segments = 24;

			Vector3 previous = origin;

			for (int i = 0; i <= segments; i++)
			{
				float t = i / (float)segments;

				float angleDeg = Mathf.Lerp(-maxSwingDeg, maxSwingDeg, t);

				Vector3 axis = aboutX ? Vector3.right : Vector3.up;

				Vector3 dir =
					restRotation
					* (Quaternion.AngleAxis(angleDeg, axis)
						* Vector3.forward);

				Vector3 point = origin + dir * radius;

				if (i > 0)
				{
					Gizmos.DrawLine(previous, point);
				}

				previous = point;
			}
		}
	}
}
