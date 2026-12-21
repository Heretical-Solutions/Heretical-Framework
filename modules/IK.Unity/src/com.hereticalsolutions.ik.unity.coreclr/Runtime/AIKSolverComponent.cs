using System.Collections.Generic;

using HereticalSolutions.Synchronization;

using UnityEngine;

using HereticalSolutions.Math.Unity;

using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace HereticalSolutions.IK.Unity
{
	/// <summary>
	/// Base class for IK solver components. Owns the chain state, goal
	/// source, drive mode and gizmo drawing; concrete solvers plug in via
	/// <see cref="CreateSolver"/>.
	/// </summary>
	/// <remarks>
	/// Per-frame flow: optionally read transforms into the chain state,
	/// solve, optionally write the solved state back to transforms blended
	/// by <see cref="weight"/>. Exactly one drive mode is active.
	/// </remarks>
	public abstract class AIKSolverComponent
		: MonoBehaviour,
		  ISynchronizable
	{
		[Header("Chain")]

		[Tooltip("Joint components in root-to-tip order. Auto-collected " +
			"from children when Auto Collect is enabled.")]
		[SerializeField]
		protected IKJointComponent[] joints;

		[Tooltip("Collect joint components from the transform hierarchy " +
			"below this object on Start.")]
		[SerializeField]
		protected bool autoCollect = true;

		[Header("Goal")]

		[Tooltip("Transform whose position (and optionally rotation) is " +
			"the solve target.")]
		[SerializeField]
		protected Transform target;

		[Tooltip("Match the end effector's rotation to the target.")]
		[SerializeField]
		protected bool matchRotation;

		[SerializeField]
		[Range(0f, 1f)]
		protected float rotationWeight = 1f;

		[Tooltip("Optional pole transform biasing interior joints.")]
		[SerializeField]
		protected Transform pole;

		[Header("Planar projection")]

		[Tooltip("Project the target position onto a plane through the chain " +
			"root before solving. Keeps the solve planar even when the " +
			"target moves off-plane. Used by the 2D components.")]
		[SerializeField]
		protected bool projectTargetToPlane;

		[Tooltip("Plane normal in the chain root's local frame.")]
		[SerializeField]
		protected Vector3 targetPlaneNormal = Vector3.forward;

		[Header("Precision")]

		[SerializeField]
		protected int maxIterations = 10;

		[SerializeField]
		protected float tolerance = 0.001f;

		[Header("Blending")]

		[SerializeField]
		[Range(0f, 1f)]
		protected float weight = 1f;

		[Header("Drive")]

		[SerializeField]
		protected EIKDriveMode driveMode = EIKDriveMode.LateUpdate;

		[SerializeField]
		protected bool readTransforms = true;

		[SerializeField]
		protected bool writeTransforms = true;

		[Header("Rig style")]

		[Tooltip("How the joint transforms are arranged. Nested: each joint " +
			"is a child of the previous (typical skeleton). Siblings: all " +
			"joints share a common parent and are spaced by world position " +
			"(the Tentacles playground style). Detected automatically when " +
			"Auto is set.")]
		[SerializeField]
		protected EIKRigStyle rigStyle = EIKRigStyle.Auto;

		// ---------------------------------------------------------------
		// State
		// ---------------------------------------------------------------

		protected IKChainState chain;

		protected IIKSolver solver;

		private bool initialized;

		// ---------------------------------------------------------------
		// Solver
		// ---------------------------------------------------------------

		/// <summary>
		/// Creates the concrete solver instance. Called once on Start.
		/// </summary>
		protected abstract IIKSolver CreateSolver();

		/// <summary>
		/// The most recent solver error (world units).
		/// </summary>
		public float LastError => solver?.LastError ?? 0f;

		/// <summary>
		/// Iterations used by the most recent solve.
		/// </summary>
		public int LastIterationCount => solver?.LastIterationCount ?? 0;

		// ---------------------------------------------------------------
		// Unity lifecycle
		// ---------------------------------------------------------------

		protected virtual void Start()
		{
			InitializeChain();
		}

		private void LateUpdate()
		{
			if (driveMode == EIKDriveMode.LateUpdate)
			{
				SolveNow();
			}
		}

		// ---------------------------------------------------------------
		// ISynchronizable
		// ---------------------------------------------------------------

		public void Synchronize()
		{
			if (driveMode == EIKDriveMode.Synchronizable)
			{
				SolveNow();
			}
		}

		// ---------------------------------------------------------------
		// Public API
		// ---------------------------------------------------------------

		/// <summary>
		/// Runs one solve pass immediately, regardless of drive mode.
		/// </summary>
		public void SolveNow()
		{
			if (!initialized)
			{
				InitializeChain();
			}

			if (!initialized || target == null)
			{
				return;
			}

			if (readTransforms)
			{
				ReadTransforms();
			}

			var goal = BuildGoal();

			var settings = new IKSolveSettings
			{
				MaxIterations = maxIterations,
				Tolerance = tolerance,
				Weight = weight
			};

			solver.Solve(ref chain, goal, settings);

			if (writeTransforms)
			{
				WriteTransforms(weight);
			}
		}

		// ---------------------------------------------------------------
		// Chain setup
		// ---------------------------------------------------------------

		/// <summary>
		/// Builds the runtime chain state from the configured joints.
		/// </summary>
		public void InitializeChain()
		{
			if (autoCollect)
			{
				CollectJointsFromHierarchy();
			}

			if (joints == null || joints.Length == 0)
			{
				return;
			}

			// Filter out null entries defensively.
			var valid = new List<IKJointComponent>(joints.Length);

			foreach (var j in joints)
			{
				if (j != null)
				{
					valid.Add(j);
				}
			}

			if (valid.Count == 0)
			{
				return;
			}

			joints = valid.ToArray();

			int count = joints.Length;

			var state = new IKChainState
			{
				RestLocalRotations = new NQuaternion[count],
				LocalRotations = new NQuaternion[count],
				Lengths = new float[count],
				Constraints = new IKJointConstraint[count],
				BoneDirectionsLocal = new NVector3[count]
			};

			// Derive bone lengths, bone directions and rest pose from the
			// hierarchy.
			for (int i = 0; i < count; i++)
			{
				state.Constraints[i] = joints[i].BuildConstraint();

				state.Lengths[i] = ResolveLength(i, count);

				state.BoneDirectionsLocal[i] = ResolveBoneDirection(i, count);

				state.RestLocalRotations[i] = ResolveRestRotation(i);
				state.LocalRotations[i] = state.RestLocalRotations[i];
			}

			// The root transform anchors the FIRST joint: its position is the
			// base of bone 0, and its parent supplies the reference frame for
			// joint 0's local rotation.
			Transform rootParent = joints[0].transform.parent;

			state.RootPosition = joints[0].transform.position.ToNumerics();

			if (rootParent != null)
			{
				state.RootRotation = rootParent.rotation.ToNumerics();
			}
			else
			{
				state.RootRotation = NQuaternion.Identity;
			}

			chain = state;

			solver = CreateSolver();

			initialized = chain.IsValid;
		}

		private void CollectJointsFromHierarchy()
		{
			var found = new List<IKJointComponent>();

			// Include a joint on the same GameObject as the solver, then
			// walk descendants in hierarchy order.
			var self = GetComponent<IKJointComponent>();

			if (self != null)
			{
				found.Add(self);
			}

			CollectJointsRecursive(transform, found);

			joints = found.ToArray();
		}

		private static void CollectJointsRecursive(
			Transform node,
			List<IKJointComponent> found)
		{
			foreach (Transform child in node)
			{
				var joint = child.GetComponent<IKJointComponent>();

				if (joint != null)
				{
					found.Add(joint);
				}

				CollectJointsRecursive(child, found);
			}
		}

		/// <summary>
		/// The rest (bind-pose) local rotation captured for a joint. The
		/// default is the transform's current local rotation; planar solvers
		/// override this to identity so per-segment rest rotations (visual
		/// noise on a planar rig) do not skew the solve.
		/// </summary>
		protected virtual NQuaternion ResolveRestRotation(int index)
		{
			Quaternion local = joints[index].transform.localRotation;

			return local.ToNumerics();
		}

		private float ResolveLength(int index, int count)
		{
			var joint = joints[index];

			if (joint.AutoLength && index + 1 < count)
			{
				return Vector3.Distance(
					joints[index].transform.position,
					joints[index + 1].transform.position);
			}

			return joint.Length;
		}

		/// <summary>
		/// The bone direction in the joint's rest local frame (the frame the
		/// chain composes). For a nested rig this is the joint's own local
		/// frame; for a sibling rig it is the shared parent frame (since
		/// chain local rotations are incremental in that frame). Derived from
		/// the world-space offset to the next joint; the tip continues the
		/// previous bone's direction.
		/// </summary>
		protected virtual NVector3 ResolveBoneDirection(int index, int count)
		{
			Transform self = joints[index].transform;

			// World-space bone direction.
			Vector3 worldDirection;

			if (index + 1 < count)
			{
				Vector3 offset =
					joints[index + 1].transform.position
					- self.position;

				worldDirection = offset.sqrMagnitude > 1e-12f
					? offset.normalized
					: self.forward;
			}
			else if (index > 0)
			{
				// Tip: continue the previous bone's world direction.
				Vector3 prevOffset =
					self.position - joints[index - 1].transform.position;

				worldDirection = prevOffset.sqrMagnitude > 1e-12f
					? prevOffset.normalized
					: self.forward;
			}
			else
			{
				// Single joint: use the authored direction (local space),
				// carried to world.
				worldDirection = self.rotation * joints[index].BoneDirection;
			}

			// Express in the frame the chain composes for this joint.
			// Nested: the joint's own rest world rotation. Siblings: the
			// shared parent frame.
			Quaternion restWorld;

			if (ResolveRigStyle() == EIKRigStyle.Siblings)
			{
				restWorld = self.parent != null
					? self.parent.rotation
					: Quaternion.identity;
			}
			else
			{
				restWorld = self.rotation;
			}

			Vector3 localDirection =
				Quaternion.Inverse(restWorld) * worldDirection;

			if (localDirection.sqrMagnitude < 1e-12f)
			{
				localDirection = Vector3.forward;
			}

			localDirection.Normalize();

			return localDirection.ToNumerics();
		}

		// ---------------------------------------------------------------
		// Transform IO
		// ---------------------------------------------------------------

		private void ReadTransforms()
		{
			int count = joints.Length;

			// Root position is the first joint's own position; the parent
			// supplies the reference frame for joint 0's local rotation.
			Transform rootParent = joints[0].transform.parent;

			chain.RootPosition = joints[0].transform.position.ToNumerics();

			NQuaternion rootFrame = NQuaternion.Identity;

			if (rootParent != null)
			{
				rootFrame = rootParent.rotation.ToNumerics();
			}

			chain.RootRotation = rootFrame;

			bool nested = ResolveRigStyle() == EIKRigStyle.Nested;

			if (nested)
			{
				// Nested: each transform's localRotation is already the
				// incremental (parent-relative) rotation the chain stores.
				for (int i = 0; i < count; i++)
				{
					Quaternion local = joints[i].transform.localRotation;

					chain.LocalRotations[i] = local.ToNumerics();
				}
			}
			else
			{
				// Siblings: transforms hold world rotations relative to a
				// shared parent frame. The chain stores INCREMENTAL local
				// rotations (FK composes them), so convert:
				//   local_i = inverse(world_{i-1}) * world_i
				NQuaternion previousWorld = rootFrame;

				for (int i = 0; i < count; i++)
				{
					Quaternion world = joints[i].transform.rotation;

					NQuaternion worldQ = world.ToNumerics();

					chain.LocalRotations[i] = NQuaternion.Normalize(
						(NQuaternion.Inverse(previousWorld) * worldQ));

					previousWorld = worldQ;
				}
			}
		}

		private void WriteTransforms(float blend)
		{
			int count = joints.Length;

			// Re-derive world geometry to write back.
			var positions = new NVector3[count + 1];
			var worldRotations = new NQuaternion[count];

			ForwardKinematics.Evaluate(chain, positions, worldRotations);

			bool nested = ResolveRigStyle() == EIKRigStyle.Nested;

			for (int i = 0; i < count; i++)
			{
				Transform t = joints[i].transform;

				// Position comes straight from FK (world space).
				Vector3 targetPos = positions[i].ToUnity();

				Quaternion targetLocal;

				if (nested)
				{
					// Nested: the chain's local rotation IS the transform's
					// local rotation (parent-relative).
					targetLocal = new Quaternion(
						chain.LocalRotations[i].X,
						chain.LocalRotations[i].Y,
						chain.LocalRotations[i].Z,
						chain.LocalRotations[i].W);
				}
				else
				{
					// Siblings: the transform's local rotation is relative
					// to the shared parent. The desired world rotation is the
					// FK world rotation; convert into the parent's frame.
					Quaternion desiredWorld = new Quaternion(
						worldRotations[i].X,
						worldRotations[i].Y,
						worldRotations[i].Z,
						worldRotations[i].W);

					targetLocal = t.parent != null
						? Quaternion.Inverse(t.parent.rotation) * desiredWorld
						: desiredWorld;
				}

				if (blend >= 1f)
				{
					t.position = targetPos;
					t.localRotation = targetLocal;
				}
				else
				{
					t.position = Vector3.Lerp(t.position, targetPos, blend);
					t.localRotation = Quaternion.Slerp(
						t.localRotation, targetLocal, blend);
				}
			}
		}

		/// <summary>
		/// Resolves the effective rig style, auto-detecting when set to Auto:
		/// nested when a joint's parent is the previous joint.
		/// </summary>
		protected EIKRigStyle ResolveRigStyle()
		{
			if (rigStyle != EIKRigStyle.Auto)
			{
				return rigStyle;
			}

			if (joints != null && joints.Length > 1
				&& joints[0] != null && joints[1] != null)
			{
				return joints[1].transform.parent == joints[0].transform
					? EIKRigStyle.Nested
					: EIKRigStyle.Siblings;
			}

			return EIKRigStyle.Nested;
		}

		private IKGoal BuildGoal()
		{
			NVector3 targetPosition = target.position.ToNumerics();

			if (projectTargetToPlane)
			{
				// Project the target onto the plane through the chain root
				// whose normal is targetPlaneNormal expressed in the root
				// reference frame (the parent of joint 0).
				Transform rootParent = joints[0].transform.parent;

				Quaternion frameRotation = rootParent != null
					? rootParent.rotation
					: Quaternion.identity;

				Vector3 worldNormal =
					frameRotation * targetPlaneNormal.normalized;

				Vector3 rootPosition = joints[0].transform.position;

				Vector3 offset = target.position - rootPosition;

				float distanceToPlane =
					Vector3.Dot(offset, worldNormal);

				Vector3 projected =
					target.position - worldNormal * distanceToPlane;

				targetPosition = projected.ToNumerics();
			}

			var goal = new IKGoal
			{
				Position = targetPosition
			};

			if (matchRotation)
			{
				goal.HasRotationGoal = true;
				goal.Rotation = target.rotation.ToNumerics();
				goal.RotationWeight = rotationWeight;
			}

			if (pole != null)
			{
				goal.HasPole = true;
				goal.PolePosition = pole.position.ToNumerics();
			}

			return goal;
		}

		// ---------------------------------------------------------------
		// Gizmos
		// ---------------------------------------------------------------

		private void OnDrawGizmos()
		{
			if (joints == null || joints.Length == 0)
			{
				return;
			}

			var previousColor = Gizmos.color;

			// Draw bones.
			Gizmos.color = Color.white;

			for (int i = 0; i < joints.Length; i++)
			{
				if (joints[i] == null)
				{
					continue;
				}

				Vector3 start = joints[i].transform.position;

				Vector3 end = i + 1 < joints.Length && joints[i + 1] != null
					? joints[i + 1].transform.position
					: start + joints[i].transform.forward * joints[i].Length;

				Gizmos.DrawLine(start, end);

				Gizmos.color = Color.green;
				Gizmos.DrawSphere(start, 0.02f);
				Gizmos.color = Color.white;
			}

			// Target line.
			if (target != null && joints[0] != null)
			{
				Gizmos.color = Color.red;

				var lastJoint = joints[joints.Length - 1];

				if (lastJoint != null)
				{
					Vector3 tip =
						lastJoint.transform.position
						+ lastJoint.transform.forward * lastJoint.Length;

					Gizmos.DrawLine(tip, target.position);
				}
			}

			Gizmos.color = previousColor;
		}
	}
}
