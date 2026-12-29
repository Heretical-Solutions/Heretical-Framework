using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.Ozz.Runtime;

using OzzC;

namespace HereticalSolutions.CharacterAnimation
{
	/// <summary>
	/// The skeleton/skinning bridge: converts an ozz skeleton (joint names,
	/// parent indices, and rest-pose local transforms) into the framework's
	/// shared <see cref="SkeletonModel"/> representation, plus the index mapping
	/// between ozz joint order and the topologically sorted skeleton's bone
	/// order.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This is the seam that makes the three capability families share one
	/// skeleton: the Ozz module produces the joint data, this bridge lands it as
	/// the <see cref="SkeletonModel"/> the AnimationRetargeting passes map and
	/// the IK chains solve, and the engine skins from the resulting
	/// <see cref="PoseState"/>. ozz rest poses are parent-relative local
	/// transforms, which map directly onto <see cref="BoneDefinition"/> rest
	/// fields; <see cref="SkeletonFactory"/> topologically sorts the bones (ozz
	/// joint order is not assumed to be sorted), so the bridge records the
	/// joint↔bone index mapping in both directions.
	/// </para>
	/// <para>
	/// <see cref="FromJoints"/> is the pure-managed, headless-testable core;
	/// <see cref="FromSkeleton"/> is the thin native loader that reads the joint
	/// data off an <see cref="OzzSkeletonHandle"/> and delegates to it.
	/// </para>
	/// </remarks>
	public sealed class OzzSkeletonBridge
	{
		private readonly SkeletonModel _skeleton;

		private readonly string[] _jointNames;

		private readonly int[] _jointToBone;

		private readonly int[] _boneToJoint;

		private OzzSkeletonBridge(
			SkeletonModel skeleton,
			string[] jointNames,
			int[] jointToBone,
			int[] boneToJoint)
		{
			_skeleton = skeleton;
			_jointNames = jointNames;
			_jointToBone = jointToBone;
			_boneToJoint = boneToJoint;
		}

		/// <summary>
		/// The shared skeleton representation built from the ozz joint data.
		/// </summary>
		public SkeletonModel Skeleton
		{
			get => _skeleton;
		}

		/// <summary>
		/// The number of ozz joints (== the skeleton's bone count).
		/// </summary>
		public int JointCount
		{
			get => _jointNames.Length;
		}

		/// <summary>
		/// The ozz joint name (== the bone id) at <paramref name="ozzJoint"/>.
		/// </summary>
		/// <param name="ozzJoint">The ozz joint index.</param>
		/// <returns>The joint name.</returns>
		public string JointName(int ozzJoint)
		{
			return _jointNames[ozzJoint];
		}

		/// <summary>
		/// Maps an ozz joint index to the skeleton's bone index (the same bone,
		/// in <see cref="SkeletonModel"/>'s topological order).
		/// </summary>
		/// <param name="ozzJoint">The ozz joint index.</param>
		/// <returns>The skeleton bone index.</returns>
		public int ToBoneIndex(int ozzJoint)
		{
			return _jointToBone[ozzJoint];
		}

		/// <summary>
		/// Maps a skeleton bone index back to the ozz joint index.
		/// </summary>
		/// <param name="boneIndex">The skeleton bone index.</param>
		/// <returns>The ozz joint index.</returns>
		public int ToJointIndex(int boneIndex)
		{
			return _boneToJoint[boneIndex];
		}

		/// <summary>
		/// Loads the joint data off a native ozz skeleton handle and builds the
		/// bridge.
		/// </summary>
		/// <param name="skeleton">The native ozz skeleton handle (must be valid).</param>
		/// <returns>The bridge over the handle's skeleton.</returns>
		/// <exception cref="ArgumentException">
		/// <paramref name="skeleton"/> is an invalid (null) handle.
		/// </exception>
		public static OzzSkeletonBridge FromSkeleton(OzzSkeletonHandle skeleton)
		{
			if (!skeleton.IsValid)
			{
				throw new ArgumentException(
					"The ozz skeleton handle is invalid (null).",
					nameof(skeleton));
			}

			int jointCount = skeleton.NumJoints;

			var names = new string[jointCount];

			var parents = new int[jointCount];

			var restPoses = new ozzc_Transform[jointCount];

			for (int joint = 0; joint < jointCount; joint++)
			{
				names[joint] = skeleton.JointName(joint);
				parents[joint] = skeleton.JointParent(joint);
			}

			skeleton.RestPoses(restPoses);

			return FromJoints(names, parents, restPoses);
		}

		/// <summary>
		/// Builds the bridge from raw ozz joint data (the pure-managed,
		/// headless-testable core).
		/// </summary>
		/// <remarks>
		/// Each joint becomes a <see cref="BoneDefinition"/> whose id is the
		/// joint name (falling back to <c>joint&lt;index&gt;</c> when the name is
		/// null/empty), whose parent is <paramref name="jointParents"/>'s entry,
		/// and whose rest local transform is <paramref name="restPoses"/>'s entry
		/// (ozz rest poses are parent-relative, mapping directly onto the rest
		/// fields). <see cref="SkeletonFactory"/> topologically sorts the bones;
		/// the joint↔bone index mapping is recorded in both directions.
		/// </remarks>
		/// <param name="jointNames">
		/// Per-ozz-joint names (bone ids); null/empty entries fall back to
		/// <c>joint&lt;index&gt;</c>.
		/// </param>
		/// <param name="jointParents">
		/// Per-ozz-joint parent indices (-1 for the root).
		/// </param>
		/// <param name="restPoses">
		/// Per-ozz-joint rest-pose local transforms.
		/// </param>
		/// <returns>The bridge over the built skeleton.</returns>
		/// <exception cref="ArgumentException">
		/// Any array is null, empty, or the lengths disagree.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The joint data has no root joint (no parent index of -1).
		/// </exception>
		public static OzzSkeletonBridge FromJoints(
			string[] jointNames,
			int[] jointParents,
			ozzc_Transform[] restPoses)
		{
			if (jointNames == null)
			{
				throw new ArgumentNullException(nameof(jointNames));
			}

			if (jointParents == null)
			{
				throw new ArgumentNullException(nameof(jointParents));
			}

			if (restPoses == null)
			{
				throw new ArgumentNullException(nameof(restPoses));
			}

			int jointCount = jointNames.Length;

			if (jointCount == 0
				|| jointParents.Length != jointCount
				|| restPoses.Length != jointCount)
			{
				throw new ArgumentException(
					$"Joint data must be non-empty and equal-length " +
					$"(names {jointNames.Length}, parents {jointParents.Length}, " +
					$"restPoses {restPoses.Length}).",
					nameof(jointNames));
			}

			var bones = new List<BoneDefinition>(jointCount);

			string rootBoneId = null;

			for (int joint = 0; joint < jointCount; joint++)
			{
				string name = jointNames[joint];

				string id = string.IsNullOrEmpty(name)
					? "joint" + joint
					: name;

				ozzc_Transform rest = restPoses[joint];

				bones.Add(new BoneDefinition
				{
					Id = id,
					Name = name,
					ParentIndex = jointParents[joint],
					RestLocalPosition = new Vector3(
						rest.translation.x,
						rest.translation.y,
						rest.translation.z),
					RestLocalRotation = new Quaternion(
						rest.rotation.x,
						rest.rotation.y,
						rest.rotation.z,
						rest.rotation.w),
					RestLocalScale = new Vector3(
						rest.scale.x,
						rest.scale.y,
						rest.scale.z),
					Role = BoneRole.Deforming,
					RetargetEnabled = true
				});

				if (rootBoneId == null && jointParents[joint] == -1)
				{
					rootBoneId = id;
				}
			}

			if (rootBoneId == null)
			{
				throw new InvalidOperationException(
					"The ozz joint data has no root joint (no parent index of -1).");
			}

			SkeletonModel skeleton = new SkeletonFactory().Create(bones, rootBoneId);

			var jointToBone = new int[jointCount];

			var boneToJoint = new int[skeleton.BoneCount];

			for (int joint = 0; joint < jointCount; joint++)
			{
				string id = string.IsNullOrEmpty(jointNames[joint])
					? "joint" + joint
					: jointNames[joint];

				int boneIndex = skeleton.IndexOf(id);

				jointToBone[joint] = boneIndex;

				boneToJoint[boneIndex] = joint;
			}

			return new OzzSkeletonBridge(
				skeleton,
				CloneNames(jointNames, jointCount),
				jointToBone,
				boneToJoint);
		}

		private static string[] CloneNames(string[] jointNames, int jointCount)
		{
			var names = new string[jointCount];

			for (int joint = 0; joint < jointCount; joint++)
			{
				names[joint] = string.IsNullOrEmpty(jointNames[joint])
					? "joint" + joint
					: jointNames[joint];
			}

			return names;
		}
	}
}