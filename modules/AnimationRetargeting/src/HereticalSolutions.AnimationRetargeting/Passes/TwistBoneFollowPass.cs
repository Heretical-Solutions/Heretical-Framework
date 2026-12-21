using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.Math;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Order-30 pass: twist distribution (architecture doc §7) — target
	/// helper bones that sit between a mapped parent and a mapped child
	/// follow the parent's local rotation delta, slerp-split by a per-bone
	/// follow weight.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A bone qualifies when all of the following hold:
	/// </para>
	/// <list type="bullet">
	/// <item><description>its <see cref="BoneDefinition.Role"/> is
	/// <see cref="BoneRole.Helper"/>;</description></item>
	/// <item><description>it is unmapped (no mapping entry drives it) and
	/// retarget-enabled;</description></item>
		/// <item><description>its direct parent is mapped, and the nearest
		/// mapped descendant in the helper's own subtree exists — i.e. the
		/// helper lies strictly between two mapped bones (classic twist
		/// roll-offs like forearm_twist between elbow and
		/// wrist).</description></item>
	/// </list>
	/// <para>
		/// The parent's local rotation delta (current vs. rest, as the FK
		/// pass solved it) is slerp-split by the bone's follow weight and
		/// applied onto the helper's rest local rotation. Children of the
		/// helper (the wrist among them) keep their own solved locals and
		/// inherit exactly the intended share of the roll — the helper's
		/// world transform and its subtree's are republished in the
		/// context scratch arrays.
	/// </para>
	/// <para>
	/// Difference to the retargeter's HelperFollow
	/// (<see cref="RetargetSettings.HelperFollowWeight"/>): that
	/// mechanism is a transfer fallback — it fires for any unmapped helper
	/// regardless of its place in the hierarchy, inherits from the nearest
	/// mapped ancestor in the <em>source</em> pose's local space, and runs
	/// inside the FK transfer itself. This pass is explicit twist
	/// distribution: it fires only for helpers sandwiched between mapped
	/// bones, reads the parent's <em>target</em> local delta (already
	/// retargeted, weight-adjusted), and runs after the FK pass. Keep
	/// both: when both are enabled the retargeter fallback applies first and
	/// this pass overwrites qualifying bones with the twist distribution
	/// result; bones the FK pass left at rest are handled here alone.
	/// </para>
		/// <para>
		/// Qualifying bones and their parents are resolved once per
		/// context instance and cached (mirroring the retarget context's
		/// own entry-cache contract: swaps of skeletons or profile must be
		/// followed by <see cref="RetargetContext.Invalidate"/> on a fresh
		/// or invalidated context).
		/// </para>
	/// </remarks>
	public sealed class TwistBoneFollowPass : IPass
	{
		// Cached per-helper resolved data.
		private struct HelperCache
		{
			public int HelperIndex;

			public int ParentIndex;

			public string BoneId;
		}

		private HelperCache[] _helpers;

		private RetargetContext _preparedFor;

		/// <summary>
		/// Creates the pass with default settings.
		/// </summary>
		public TwistBoneFollowPass()
		{
			Config = new TwistBoneFollowPassConfig();
		}

		/// <inheritdoc/>
		public string Name
		{
			get => "Twist Bone Follow";
		}

		/// <inheritdoc/>
		public bool Enabled { get; set; } = true;

		/// <inheritdoc/>
		public int Order
		{
			get => 30;
		}

		/// <summary>
		/// Pass settings (see <see cref="TwistBoneFollowPassConfig"/>).
		/// </summary>
		public TwistBoneFollowPassConfig Config { get; }

		/// <inheritdoc/>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="ctx"/> is <c>null</c>.
		/// </exception>
		public void Apply(PassContext ctx)
		{
			if (ctx == null)
			{
				throw new ArgumentNullException(nameof(ctx));
			}

			RetargetContext retarget = ctx.Retarget;

			if (!retarget.IsPrepared)
			{
				retarget.Prepare();
			}

			if (!ReferenceEquals(_preparedFor, retarget))
			{
				BuildCache(retarget);
			}

			if (_helpers.Length == 0)
			{
				return;
			}

			SkeletonModel target = retarget.Target;

			PoseState targetPose = retarget.TargetPose;

			BoneDefinition[] targetBones = target.Bones;

			Quaternion[] targetWorldRotations = retarget.TargetWorldRotations;

			for (int h = 0; h < _helpers.Length; h++)
			{
				ref HelperCache helper = ref _helpers[h];

				float weight = NumericsHelpers.Clamp01(
					Config.GetFollowWeight(helper.BoneId));

				if (weight <= 0f)
				{
					continue;
				}

				BoneDefinition parentBone = targetBones[helper.ParentIndex];

				// The parent's local rotation delta (current vs. rest), as
				// the FK pass solved it.
				Quaternion parentCurrentLocal = Quaternion.Normalize(
					targetPose.Local[helper.ParentIndex].LocalRotation);

				Quaternion parentLocalDelta = Quaternion.Normalize(
					parentCurrentLocal
					* Quaternion.Inverse(
						Quaternion.Normalize(parentBone.RestLocalRotation)));

				if (parentLocalDelta.W < 0f)
				{
					// Hemisphere-normalize so the slerp takes the short
					// path (System.Numerics.Slerp is not sign-stable).
					parentLocalDelta = new Quaternion(
						-parentLocalDelta.X,
						-parentLocalDelta.Y,
						-parentLocalDelta.Z,
						-parentLocalDelta.W);
				}

				BoneDefinition helperBone = targetBones[helper.HelperIndex];

				BonePose pose = targetPose.Local[helper.HelperIndex];

				pose.LocalRotation = Quaternion.Normalize(
					Quaternion.Slerp(
						Quaternion.Normalize(helperBone.RestLocalRotation),
						Quaternion.Normalize(
							parentLocalDelta
							* Quaternion.Normalize(
								helperBone.RestLocalRotation)),
						weight));

				targetPose.SetLocal(helper.HelperIndex, pose);

				// Publish the helper's world and refresh its subtree so
				// downstream passes (and the curve build) read coherent
				// worlds for the bones that hang below the helper.
				int parentIndex = helperBone.ParentIndex;

				Quaternion parentWorld = parentIndex >= 0
					? targetWorldRotations[parentIndex]
					: Quaternion.Identity;

				targetWorldRotations[helper.HelperIndex] =
					Quaternion.Normalize(parentWorld * pose.LocalRotation);

				foreach (int descendant in target.Descendants(helper.HelperIndex))
				{
					int descendantParent = targetBones[descendant].ParentIndex;

					Quaternion descendantParentWorld =
						targetWorldRotations[descendantParent];

					BonePose descendantPose = targetPose.Local[descendant];

					targetWorldRotations[descendant] = Quaternion.Normalize(
						descendantParentWorld
						* descendantPose.LocalRotation);

					retarget.TargetWorldPositions[descendant] =
						retarget.TargetWorldPositions[descendantParent]
						+ Vector3.Transform(
							descendantPose.LocalPosition,
							descendantParentWorld);
				}
			}
		}

		// Resolves the qualifying helpers and their nearest mapped
		// ancestors once per prepare.
		private void BuildCache(RetargetContext retarget)
		{
			SkeletonModel target = retarget.Target;

			BoneDefinition[] targetBones = target.Bones;

			int[] mappingEntryByTargetBone = retarget.MappingEntryByTargetBone;
			int[] sourceBoneByTargetBone = retarget.SourceBoneByTargetBone;

			var helpers = new System.Collections.Generic.List<HelperCache>();

			for (int i = 0; i < targetBones.Length; i++)
			{
				BoneDefinition bone = targetBones[i];

				if (bone.Role != BoneRole.Helper
					|| !bone.RetargetEnabled)
				{
					continue;
				}

				// The helper itself must be unmapped (a mapped helper is
				// driven by the FK transfer).
				if (mappingEntryByTargetBone[i] >= 0
					&& sourceBoneByTargetBone[i] >= 0)
				{
					continue;
				}

				// The helper must sit strictly BETWEEN two mapped bones:
				// its direct parent is mapped, and a mapped bone exists in
				// its own subtree (the child the helper rolls toward).
				int parentIndex = bone.ParentIndex;

				if (parentIndex < 0
					|| mappingEntryByTargetBone[parentIndex] < 0
					|| sourceBoneByTargetBone[parentIndex] < 0)
				{
					continue;
				}

				bool hasMappedDescendant = false;

				foreach (int descendant in target.Descendants(i))
				{
					if (mappingEntryByTargetBone[descendant] >= 0
						&& sourceBoneByTargetBone[descendant] >= 0)
					{
						hasMappedDescendant = true;

						break;
					}
				}

				if (!hasMappedDescendant)
				{
					continue;
				}

				helpers.Add(new HelperCache
				{
					HelperIndex = i,
					ParentIndex = parentIndex,
					BoneId = bone.Id
				});
			}

			_helpers = helpers.ToArray();

			_preparedFor = retarget;
		}
	}
}
