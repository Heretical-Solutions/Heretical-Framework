using System;
using System.Numerics;

namespace HereticalSolutions.AnimationRetargeting.Skeleton
{
	/// <summary>
	/// Mutable pose (local TRS per bone) plus lazily evaluated world
	/// transform caches.
	/// </summary>
	/// <remarks>
	/// <see cref="SetLocal"/> marks the pose dirty; <see cref="EvaluateWorld"/>
	/// recomputes the caches with a single parent-ordered forward-kinematics
	/// pass and clears the flag. The dirty tracking is a single global flag
	/// (full O(n) pass on every evaluation) — the simplest correct version;
	/// per-subtree dirty tracking can be added if profiling demands it.
	/// World arrays are cache lines reused across frames, so editor scrubbing
	/// is allocation-free after warm-up.
	/// </remarks>
	public sealed class PoseState
	{
		// World scale cache, needed to compose child positions under scaled
		// parents (component-wise; no shear support — the SkeletonModel rest
		// FK convention). Not exposed per the spec surface.
		private readonly Vector3[] _worldScales;

		private bool _isDirty = true;

		/// <summary>
		/// Creates a pose for <paramref name="skeleton"/>. Buffers are
		/// allocated zero-initialized; call <see cref="CaptureRestFrom"/> to
		/// start from the rest pose. World caches are computed on the first
		/// <see cref="EvaluateWorld"/> call.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="skeleton"/> is <c>null</c>.
		/// </exception>
		public PoseState(SkeletonModel skeleton)
		{
			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			Skeleton = skeleton;

			int boneCount = skeleton.BoneCount;

			Local = new BonePose[boneCount];
			WorldPositions = new Vector3[boneCount];
			WorldRotations = new Quaternion[boneCount];
			_worldScales = new Vector3[boneCount];
		}

		private PoseState(
			SkeletonModel skeleton,
			BonePose[] local,
			Vector3[] worldPositions,
			Quaternion[] worldRotations,
			Vector3[] worldScales,
			bool isDirty)
		{
			Skeleton = skeleton;
			Local = local;
			WorldPositions = worldPositions;
			WorldRotations = worldRotations;
			_worldScales = worldScales;
			_isDirty = isDirty;
		}

		/// <summary>The skeleton this pose is evaluated against.</summary>
		public SkeletonModel Skeleton { get; }

		/// <summary>Local-space pose per bone (skeleton order).</summary>
		public BonePose[] Local { get; }

		/// <summary>World position cache (valid after <see cref="EvaluateWorld"/>).</summary>
		public Vector3[] WorldPositions { get; }

		/// <summary>World rotation cache (valid after <see cref="EvaluateWorld"/>).</summary>
		public Quaternion[] WorldRotations { get; }

		/// <summary>
		/// <c>true</c> when a <see cref="SetLocal"/> call happened after the
		/// last <see cref="EvaluateWorld"/> (or no evaluation ran yet).
		/// </summary>
		public bool IsDirty
		{
			get => _isDirty;
		}

		/// <summary>
		/// Sets the local pose of one bone and marks the pose dirty.
		/// </summary>
		/// <param name="bone">Bone index (skeleton order).</param>
		/// <param name="pose">The new local pose.</param>
		public void SetLocal(int bone, in BonePose pose)
		{
			Local[bone] = pose;

			_isDirty = true;
		}

		/// <summary>
		/// Recomputes the world caches with a single parent-ordered
		/// forward-kinematics pass (topological FK over the skeleton order).
		/// No-op when the pose is clean.
		/// </summary>
		public void EvaluateWorld()
		{
			if (!_isDirty)
			{
				return;
			}

			BoneDefinition[] bones = Skeleton.Bones;

			for (int i = 0; i < bones.Length; i++)
			{
				BonePose pose = Local[i];

				Quaternion localRotation = Quaternion.Normalize(pose.LocalRotation);

				int parentIndex = bones[i].ParentIndex;

				if (parentIndex < 0)
				{
					WorldPositions[i] = pose.LocalPosition;
					WorldRotations[i] = localRotation;
					_worldScales[i] = pose.LocalScale;
				}
				else
				{
					Quaternion parentRotation = WorldRotations[parentIndex];

					// Component-wise scale composition: matches the
					// SkeletonModel rest FK convention (no shear support).
					Vector3 parentScale = _worldScales[parentIndex];

					WorldPositions[i] = WorldPositions[parentIndex]
						+ Vector3.Transform(
							pose.LocalPosition * parentScale,
							parentRotation);

					WorldRotations[i] = Quaternion.Normalize(
						parentRotation * localRotation);

					_worldScales[i] = parentScale * pose.LocalScale;
				}
			}

			_isDirty = false;
		}

		/// <summary>
		/// Copies the skeleton's rest pose into <see cref="Local"/> and marks
		/// the pose dirty (call <see cref="EvaluateWorld"/> to refresh the
		/// world caches).
		/// </summary>
		public void CaptureRestFrom(SkeletonModel model)
		{
			if (model == null)
			{
				throw new ArgumentNullException(nameof(model));
			}

			BoneDefinition[] bones = model.Bones;

			if (Local.Length != bones.Length)
			{
				throw new ArgumentException(
					$"Skeleton mismatch: this pose has {Local.Length} bones, " +
					$"the model has {bones.Length}.",
					nameof(model));
			}

			for (int i = 0; i < bones.Length; i++)
			{
				Local[i] = new BonePose
				{
					LocalPosition = bones[i].RestLocalPosition,
					LocalRotation = bones[i].RestLocalRotation,
					LocalScale = bones[i].RestLocalScale
				};
			}

			_isDirty = true;
		}

		/// <summary>
		/// Deep copy: local pose and world caches are duplicated, so mutating
		/// the clone never affects this instance (and vice versa).
		/// </summary>
		public PoseState Clone()
		{
			return new PoseState(
				Skeleton,
				(BonePose[])Local.Clone(),
				(Vector3[])WorldPositions.Clone(),
				(Quaternion[])WorldRotations.Clone(),
				(Vector3[])_worldScales.Clone(),
				_isDirty);
		}
	}
}
