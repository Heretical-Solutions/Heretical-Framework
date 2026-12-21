using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.IK;

using HereticalSolutions.Math;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Order-20 pass: chain fill (architecture doc §6.2, §7.0) — a short
	/// source chain drives a longer target chain (e.g. source (neck, head)
	/// filling target (neck1, neck2, neck3, head)), so semantic bones land
	/// exactly while intermediate joints absorb the difference.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Per <see cref="ChainMapping"/> in the profile, per frame:
	/// </para>
	/// <list type="number">
	/// <item>
	/// <description>Compute the source chain delta <c>D</c> (the world
	/// delta of the first source chain bone from its rest pose) and the
	/// head delta <c>H</c> (the world delta of the last — semantic —
	/// source chain bone).</description>
	/// </item>
	/// <item>
	/// <description>Distribute <c>D</c>'s residual across the intermediate
	/// target joints: each intermediate receives the slerp-share of the
	/// delta <em>not</em> already accumulated by the intermediate joints
	/// before it, by <see cref="ChainMapping.IntermediateWeights"/>
	/// (uniform when <c>null</c>; Σw = 1, degenerate sums fall back to
	/// uniform). The residual convention honors both the slerp-split of
	/// §6.2 and the FK pass's output: the cumulative world bend of the
	/// intermediates is a prefix-slerp of the mapped world delta (the
	/// same aligned world-delta convention the FK pass uses — the
	/// profile's alignment rotations conjugate the delta exactly as in
	/// <see cref="PoseRetargeter"/>), so with a 1-bone source chain the
	/// intermediates' cumulative bend eases toward the endpoint's
	/// transfer instead of doubling it up.</description>
	/// </item>
	/// <item>
	/// <description>Land the LAST target chain bone exactly on its
	/// retargeted world orientation via IK: an
	/// <see cref="IKChainState"/> is built from the intermediate + end
	/// bones (rooted at the chain endpoint's current world frame; bone
	/// lengths and rest-local directions from rest world positions;
	/// constraints <see cref="IKJointConstraint.Free"/> for now —
	/// constraint authoring is a later stage), the solver selected per
	/// <see cref="ChainMapping.Solver"/> runs with
	/// <see cref="IKSolveSettings.Default"/>, and the solved locals are
	/// written back. The goal is a position + rotation goal: the position
	/// is the head's rest world position rigidly carried by the chain
	/// endpoint's frame (chain fills redistribute rotation; they do not
	/// translate the endpoint), the rotation is <c>H</c> applied to the
	/// target rest world (aligned convention, as above).</description>
	/// </item>
	/// </list>
	/// <para>
	/// Solver selection (§7.0): <see cref="EChainSolver.Auto"/> resolves to
	/// TwoBone when the IK chain has exactly 2 joints (exact, pole
	/// controlled, fastest) and to FABRIK otherwise; the explicit values
	/// map to the matching <see cref="IKSolverFactory"/> create call. The
	/// IK chain covers the chain's intermediate bones plus the semantic
	/// end bone (the endpoint itself is the fixed chain root), so a
	/// (1 source bone → 3 target bones) fill yields a 2-joint chain and
	/// selects TwoBone under Auto. <see cref="EChainSolver.Dls"/> remains
	/// the quality option for longer chains; the rotation goal is applied
	/// by the solver's own end-effector rotation step after positional
	/// convergence (IK's <c>RotationGoal</c> idiom).
	/// </para>
	/// <para>
	/// Relationship with the FK pass: <see cref="FkTransferPass"/> (order
	/// 10) transfers the full mapped delta onto any mapped target chain
	/// bone; this pass (order 20) redistributes that bend across the
	/// intermediate joints and re-lands the semantic bone, superseding the
	/// FK result inside the chain. The pass runs against whatever the
	/// preceding passes left — with a disabled FK pass it fills on top of
	/// the current pose.
	/// </para>
		/// <para>
		/// Bones are resolved once and cached per context instance and
		/// chain-mappings array; swapping the profile or replacing its
		/// <see cref="BoneMappingProfile.ChainMappings"/> array rebuilds
		/// them (mutating a chain mapping's fields in place is not
		/// observed — mirroring the retarget context's own entry-cache
		/// contract, assign a fresh array). Unresolvable or structurally
		/// invalid chains are skipped with a metric, never an exception.
		/// Solvers are cached per chain (their internal buffers size once
		/// per chain length).
		/// </para>
	/// <para>
	/// The pass writes target locals via
	/// <see cref="PoseState.SetLocal"/> and refreshes the context's target
	/// scratch world arrays for the chain bones and every descendant of
	/// the semantic bone, so downstream passes read coherent world
	/// transforms without a full FK re-evaluation.
	/// </para>
	/// </remarks>
	public sealed class ChainFillPass : IPass
	{
		// Cached per-chain resolved data (rebuilt when the retarget context
		// is re-prepared).
		private struct ChainCache
		{
			public string Label;

			public int[] SourceIndices;

			public int[] TargetIndices;

			// Slerp-split weights for the intermediate joints (Σw = 1).
			public float[] Weights;

			public Quaternion[] RestLocals;

			public float[] Lengths;

			public Vector3[] BoneDirectionsLocal;

			public Quaternion[] RestWorldRotations;

			public Vector3 HeadRestOffsetFromEndpointRest;

			public IIKSolver Solver;
		}

		private ChainCache[] _chains;

		private RetargetContext _preparedFor;

		private ChainMapping[] _cachedChainMappings;

		/// <inheritdoc/>
		public string Name
		{
			get => "Chain Fill";
		}

		/// <inheritdoc/>
		public bool Enabled { get; set; } = true;

		/// <inheritdoc/>
		public int Order
		{
			get => 20;
		}

		/// <inheritdoc/>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="ctx"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The profile declares chain mappings but the context carries no
		/// <see cref="IKSolverFactory"/>.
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

			ChainMapping[] chainMappings = retarget.Mapping.ChainMappings;

			if (chainMappings == null
				|| chainMappings.Length == 0)
			{
				return;
			}

			if (!ReferenceEquals(_preparedFor, retarget)
				|| !ReferenceEquals(_cachedChainMappings, chainMappings))
			{
				BuildCache(ctx, retarget);
			}

			if (_chains.Length == 0)
			{
				return;
			}

			if (ctx.SolverFactory == null)
			{
				throw new InvalidOperationException(
					"ChainFillPass requires an IKSolverFactory on the " +
					"PassContext (the mapping profile declares chain " +
					"mappings).");
			}

			// The source worlds are current for this frame (the FK pass
			// evaluates them; with a disabled FK pass this is the one
			// evaluation the source pose pays).
			retarget.SourcePose.EvaluateWorld();

			SkeletonModel source = retarget.Source;
			SkeletonModel target = retarget.Target;

			PoseState targetPose = retarget.TargetPose;

			BoneDefinition[] targetBones = target.Bones;

			BoneMappingProfile profile = retarget.Mapping;

			Vector3[] targetWorldPositions = retarget.TargetWorldPositions;
			Quaternion[] targetWorldRotations = retarget.TargetWorldRotations;

			for (int c = 0; c < _chains.Length; c++)
			{
				ref ChainCache chain = ref _chains[c];

				int[] sourceIndices = chain.SourceIndices;
				int[] targetIndices = chain.TargetIndices;

				int targetCount = targetIndices.Length;

				int endpointIndex = targetIndices[0];
				int headIndex = targetIndices[targetCount - 1];

				int sourceEndpointIndex = sourceIndices[0];
				int sourceHeadIndex = sourceIndices[sourceIndices.Length - 1];

				// (1) Source chain delta D (world delta of the first source
				// chain bone) and head delta H (world delta of the last
				// source chain bone).
				Quaternion endpointDelta = Quaternion.Normalize(
					Quaternion.Normalize(
						retarget.SourcePose.WorldRotations[sourceEndpointIndex])
					* Quaternion.Inverse(
						source.RestWorldRotations[sourceEndpointIndex]));

				Quaternion headDelta = Quaternion.Normalize(
					Quaternion.Normalize(
						retarget.SourcePose.WorldRotations[sourceHeadIndex])
					* Quaternion.Inverse(
						source.RestWorldRotations[sourceHeadIndex]));

				// The mapped world orientations of the endpoint and the
				// head, replicating the FK pass's transfer (aligned
				// world-delta convention): the fill distributes and lands
				// relative to exactly what the FK pass would produce.
				Quaternion endpointGoalWorld = ApplyAlignedDelta(
					endpointDelta,
					source.Bones[sourceEndpointIndex].Id,
					target,
					profile,
					endpointIndex);

				Quaternion headGoalWorld = ApplyAlignedDelta(
					headDelta,
					source.Bones[sourceHeadIndex].Id,
					target,
					profile,
					headIndex);

				int endpointParentIndex = targetBones[endpointIndex].ParentIndex;

				Quaternion endpointParentWorld = endpointParentIndex >= 0
					? targetWorldRotations[endpointParentIndex]
					: Quaternion.Identity;

				// Chain joints = every target chain bone except the
				// semantic head: the endpoint plus the intermediates.
				int jointCount = targetCount - 1;

				// (2) Distribute the endpoint delta across the chain joints
				// as a prefix-slerp: joint k carries the cumulative share
				// of D given by the prefix of the per-joint weights, so the
				// cumulative world bend eases toward the full transfer and
				// the last joint carries it in full (uniform weights:
				// 1/N, 2/N, …, 1). Local rotations are the consecutive
				// quotients; each link absorbs one share.
				Quaternion runningParentWorld = endpointParentWorld;

				for (int k = 0; k < jointCount; k++)
				{
					int boneIndex = targetIndices[k];

					float cumulative = chain.Weights[k];

					Quaternion prefixDelta = Quaternion.Normalize(
						Quaternion.Slerp(
							Quaternion.Identity,
							endpointDelta,
							NumericsHelpers.Clamp01(cumulative)));

					Quaternion distributedWorld = Quaternion.Normalize(
						prefixDelta * endpointParentWorld);

					Quaternion local = Quaternion.Normalize(
						Quaternion.Inverse(runningParentWorld)
						* distributedWorld);

					BonePose pose = targetPose.Local[boneIndex];

					pose.LocalRotation = local;

					targetPose.SetLocal(boneIndex, pose);

					targetWorldRotations[boneIndex] = distributedWorld;

					runningParentWorld = distributedWorld;
				}

				// The semantic head bone itself is NOT written here: it
				// inherits the solved chain (step 3) and its world
				// orientation is landed by the IK rotation goal.

				// (3) Land the semantic bone via IK.

				Quaternion[] localRotations =
					ctx.GetQuaternionScratch(jointCount);

				for (int k = 0; k < jointCount; k++)
				{
					localRotations[k] = Quaternion.Normalize(
						targetPose.Local[targetIndices[k]].LocalRotation);
				}

				// IK chain-state contract (see ForwardKinematics.Evaluate):
				// RootPosition/RootRotation are the frame the FIRST chain
				// joint's local rotation is expressed in — the world frame
				// of joint 0's PARENT. Joint 0 here is the endpoint itself
				// (neck1), so the root frame is the endpoint's PARENT frame
				// (root), NOT the endpoint's own frame — using the endpoint's
				// own world rotation would double-count its transfer.
				var state = new IKChainState
				{
					RootPosition = targetWorldPositions[endpointIndex],
					RootRotation = endpointParentWorld,
					RestLocalRotations = chain.RestLocals,
					LocalRotations = localRotations,
					Lengths = chain.Lengths,
					Constraints = GetFreeConstraints(jointCount),
					BoneDirectionsLocal = chain.BoneDirectionsLocal
				};

				// Position goal: pin the head at its POST-DISTRIBUTION
				// world position (rotation-only fill — the distribution
				// step placed the head deliberately; the IK landing must
				// not disturb it). The snapshot locals already carry the
				// distribution, so the pinned position is the chain's own
				// end-effector position.
				Vector3 headGoalPosition =
					ForwardKinematics.GetEndEffectorPosition(state);

				IKGoal goal = IKGoal.PositionAndRotation(
					headGoalPosition,
					headGoalWorld);

				bool solved = chain.Solver.Solve(
					ref state,
					in goal,
					IKSolveSettings.Default);

				// Write the solved locals back, then publish the worlds of
				// the chain and of everything hanging below the head.
				for (int k = 0; k < jointCount; k++)
				{
					BonePose pose = targetPose.Local[targetIndices[k]];

					pose.LocalRotation = Quaternion.Normalize(
						localRotations[k]);

					targetPose.SetLocal(targetIndices[k], pose);
				}

				RefreshChainWorlds(
					target,
					targetPose,
					targetBones,
					targetIndices,
					targetWorldPositions,
					targetWorldRotations);

				ctx.Metrics.Append(
					Name,
					chain.Label + ".Solved",
					solved ? 1f : 0f);

				ctx.Metrics.Append(
					Name,
					chain.Label + ".Iterations",
					chain.Solver.LastIterationCount);

				ctx.Metrics.Append(
					Name,
					chain.Label + ".LastError",
					chain.Solver.LastError);
			}
		}

		// Builds (or rebuilds) the resolved per-chain caches. Chains that
		// fail validation are skipped with a metric.
		private void BuildCache(PassContext ctx, RetargetContext retarget)
		{
			ChainMapping[] mappings = retarget.Mapping.ChainMappings;

			var caches = new List<ChainCache>(mappings.Length);

			SkeletonModel source = retarget.Source;
			SkeletonModel target = retarget.Target;

			for (int c = 0; c < mappings.Length; c++)
			{
				ChainMapping mapping = mappings[c];

				string label = mapping != null
					&& mapping.TargetChainBoneIds != null
					&& mapping.TargetChainBoneIds.Length > 0
						? mapping.TargetChainBoneIds[
							mapping.TargetChainBoneIds.Length - 1]
						: "chain" + c;

				if (!TryResolveChain(
					ctx,
					mapping,
					source,
					target,
					label,
					out ChainCache cache))
				{
					continue;
				}

				caches.Add(cache);
			}

			_chains = caches.ToArray();

			_preparedFor = retarget;

			_cachedChainMappings = retarget.Mapping.ChainMappings;
		}

		private bool TryResolveChain(
			PassContext ctx,
			ChainMapping mapping,
			SkeletonModel source,
			SkeletonModel target,
			string label,
			out ChainCache cache)
		{
			cache = default;

			if (mapping == null
				|| mapping.SourceChainBoneIds == null
				|| mapping.TargetChainBoneIds == null)
			{
				ctx.Metrics.Append(Name, label + ".Skipped", "null chain");

				return false;
			}

			string[] sourceIds = mapping.SourceChainBoneIds;
			string[] targetIds = mapping.TargetChainBoneIds;

			if (sourceIds.Length == 0 || targetIds.Length < 2)
			{
				ctx.Metrics.Append(
					Name,
					label + ".Skipped",
					"chain too short");

				return false;
			}

			int targetCount = targetIds.Length;

			var sourceIndices = new int[sourceIds.Length];
			var targetIndices = new int[targetCount];

			for (int i = 0; i < sourceIds.Length; i++)
			{
				sourceIndices[i] = source.IndexOf(sourceIds[i]);

				if (sourceIndices[i] < 0)
				{
					ctx.Metrics.Append(
						Name,
						label + ".Skipped",
						"unresolved source bone '" + sourceIds[i] + "'");

					return false;
				}
			}

			BoneDefinition[] targetBones = target.Bones;

			for (int i = 0; i < targetCount; i++)
			{
				targetIndices[i] = target.IndexOf(targetIds[i]);

				if (targetIndices[i] < 0)
				{
					ctx.Metrics.Append(
						Name,
						label + ".Skipped",
						"unresolved target bone '" + targetIds[i] + "'");

					return false;
				}

				if (i == 0)
				{
					continue;
				}

				// The chain must be a contiguous descendant run: every
				// link is the direct child of the previous link (bones
				// between links would silently ride along otherwise).
				if (targetBones[targetIndices[i]].ParentIndex
					!= targetIndices[i - 1])
				{
					ctx.Metrics.Append(
						Name,
						label + ".Skipped",
						"target chain is not a contiguous parent-child run");

					return false;
				}
			}

			int jointCount = targetCount - 1;

			float[] weights = ResolveWeights(
				mapping.IntermediateWeights,
				jointCount);

			var restLocals = new Quaternion[jointCount];
			var lengths = new float[jointCount];
			var directions = new Vector3[jointCount];
			var restWorldRotations = new Quaternion[jointCount];

			for (int k = 0; k < jointCount; k++)
			{
				int boneIndex = targetIndices[k];

				BoneDefinition bone = targetBones[boneIndex];

				restLocals[k] = Quaternion.Normalize(bone.RestLocalRotation);

				restWorldRotations[k] = target.RestWorldRotations[boneIndex];

				// Bone length and rest-local direction from the rest world
				// positions of this link and the next chain link.
				Vector3 offset =
					target.RestWorldPositions[targetIndices[k + 1]]
					- target.RestWorldPositions[boneIndex];

				lengths[k] = offset.Length();

				directions[k] = lengths[k] > NumericsHelpers.EPSILON
					? Vector3.Normalize(
						Vector3.Transform(
							offset,
							Quaternion.Inverse(restWorldRotations[k])))
					: Vector3.UnitZ;
			}

			cache = new ChainCache
			{
				Label = label,
				SourceIndices = sourceIndices,
				TargetIndices = targetIndices,
				Weights = weights,
				RestLocals = restLocals,
				Lengths = lengths,
				BoneDirectionsLocal = directions,
				RestWorldRotations = restWorldRotations,
				HeadRestOffsetFromEndpointRest =
					target.RestWorldPositions[targetIndices[targetCount - 1]]
					- target.RestWorldPositions[targetIndices[0]],
				Solver = CreateSolver(
					ctx.SolverFactory,
					mapping.Solver,
					jointCount)
			};

			return true;
		}

		/// <summary>
		/// Per-joint cumulative prefix fractions for the distribution, one
		/// entry per chain joint (endpoint included), monotonically rising
		/// to 1 at the last joint.
		/// </summary>
		/// <remarks>
		/// Default (no/invalid config): uniform shares — joint k carries
		/// (k+1)/N of the endpoint delta. Custom
		/// <see cref="ChainMapping.IntermediateWeights"/> entries are the
		/// relative shares of the intermediates (joints 1..N-1); the
		/// endpoint's share is the complement 1 − Σ(w), clamped to ≥ 0, and
		/// all shares are normalized to sum to 1.
		/// </remarks>
		private static float[] ResolveWeights(
			float[] configured,
			int jointCount)
		{
			var cumulative = new float[jointCount];

			if (jointCount <= 0)
			{
				return cumulative;
			}

			float uniformShare = 1f / jointCount;

			// Shares per joint (endpoint included).
			var shares = new float[jointCount];

			int intermediateCount = jointCount - 1;

			bool useUniform =
				configured == null
				|| configured.Length != intermediateCount;

			if (useUniform)
			{
				for (int i = 0; i < jointCount; i++)
				{
					shares[i] = uniformShare;
				}
			}
			else
			{
				float sum = 0f;

				for (int i = 0; i < intermediateCount; i++)
				{
					float w = configured[i] < 0f ? 0f : configured[i];

					shares[i + 1] = w;

					sum += w;
				}

				// Endpoint takes the complement (clamped); normalize.
				shares[0] = 1f - sum;

				if (shares[0] < 0f)
				{
					shares[0] = 0f;
				}

				float total = sum + shares[0];

				if (total <= NumericsHelpers.EPSILON)
				{
					for (int i = 0; i < jointCount; i++)
					{
						shares[i] = uniformShare;
					}

					total = 1f;
				}

				for (int i = 0; i < jointCount; i++)
				{
					shares[i] /= total;
				}
			}

			float acc = 0f;

			for (int i = 0; i < jointCount; i++)
			{
				acc += shares[i];

				cumulative[i] = acc;
			}

			// Kill float drift: the last joint always carries the transfer
			// in full.
			cumulative[jointCount - 1] = 1f;

			return cumulative;
		}

		// §7.0 solver selection: Auto resolves to TwoBone when the chain
		// has exactly 2 joints, FABRIK otherwise; the explicit values map
		// to the matching factory create call.
		private static IIKSolver CreateSolver(
			IKSolverFactory factory,
			EChainSolver selection,
			int jointCount)
		{
			switch (selection)
			{
				case EChainSolver.TwoBone:
					return factory.CreateTwoBone();

				case EChainSolver.Fabrik:
					return factory.CreateFabrik();

				case EChainSolver.Dls:
					return factory.CreateDampedLeastSquares();

				case EChainSolver.Ccd:
					return factory.CreateCcd();

				case EChainSolver.GradientDescent:
					return factory.CreateGradientDescent();

				default:
					return jointCount == 2
						? factory.CreateTwoBone()
						: factory.CreateFabrik();
			}
		}

		// Constraints are Free for now (constraint authoring is a later
		// stage), so a small per-frame array is acceptable; the context
		// scratch pools cover Vector3/Quaternion/float only.
		private static IKJointConstraint[] GetFreeConstraints(int jointCount)
		{
			var constraints = new IKJointConstraint[jointCount];

			for (int i = 0; i < jointCount; i++)
			{
				constraints[i] = IKJointConstraint.Free;
			}

			return constraints;
		}

		// The FK pass's aligned world-delta transfer for one bone pair
		// (architecture doc §6.1): D' = A_s · D · A_s⁻¹ applied to
		// A_t · R_rest · A_t⁻¹; missing alignments count as identity.
		private static Quaternion ApplyAlignedDelta(
			Quaternion delta,
			string sourceBoneId,
			SkeletonModel target,
			BoneMappingProfile profile,
			int targetIndex)
		{
			string targetBoneId = target.Bones[targetIndex].Id;

			bool hasSourceAlignment =
				profile.SourceAlignmentRotations.TryGetValue(
					sourceBoneId, out Quaternion sourceAlignment);

			bool hasTargetAlignment =
				profile.TargetAlignmentRotations.TryGetValue(
					targetBoneId, out Quaternion targetAlignment);

			if (hasSourceAlignment || hasTargetAlignment)
			{
				if (!hasSourceAlignment)
				{
					sourceAlignment = Quaternion.Identity;
				}

				if (!hasTargetAlignment)
				{
					targetAlignment = Quaternion.Identity;
				}

				Quaternion alignedDelta = Quaternion.Normalize(
					sourceAlignment
					* delta
					* Quaternion.Inverse(sourceAlignment));

				return Quaternion.Normalize(
					alignedDelta
					* targetAlignment
					* target.RestWorldRotations[targetIndex]
					* Quaternion.Inverse(targetAlignment));
			}

			return Quaternion.Normalize(
				delta * target.RestWorldRotations[targetIndex]);
		}

		// Recomputes the world transforms of the chain bones (head
		// included) from the locals just written, then refreshes every
		// descendant of the head so nothing below the chain reads stale
		// worlds. Bone positions follow their parents (positions are never
		// modified); the head's world position lands wherever the solved
		// chain places it.
		private static void RefreshChainWorlds(
			SkeletonModel target,
			PoseState targetPose,
			BoneDefinition[] targetBones,
			int[] targetIndices,
			Vector3[] targetWorldPositions,
			Quaternion[] targetWorldRotations)
		{
			int endpointIndex = targetIndices[0];

			int endpointParent = targetBones[endpointIndex].ParentIndex;

			Quaternion parentRotation = endpointParent >= 0
				? targetWorldRotations[endpointParent]
				: Quaternion.Identity;

			Vector3 parentPosition = endpointParent >= 0
				? targetWorldPositions[endpointParent]
				: Vector3.Zero;

			int headIndex = targetIndices[targetIndices.Length - 1];

			for (int k = 0; k < targetIndices.Length; k++)
			{
				int boneIndex = targetIndices[k];

				BonePose pose = targetPose.Local[boneIndex];

				targetWorldRotations[boneIndex] = Quaternion.Normalize(
					parentRotation * pose.LocalRotation);

				targetWorldPositions[boneIndex] = parentPosition
					+ Vector3.Transform(
						pose.LocalPosition,
						parentRotation);

				parentRotation = targetWorldRotations[boneIndex];
				parentPosition = targetWorldPositions[boneIndex];
			}

			foreach (int descendant in target.Descendants(headIndex))
			{
				int descendantParent = targetBones[descendant].ParentIndex;

				BonePose pose = targetPose.Local[descendant];

				Quaternion rotation = targetWorldRotations[descendantParent];

				targetWorldRotations[descendant] = Quaternion.Normalize(
					rotation * pose.LocalRotation);

				targetWorldPositions[descendant] =
					targetWorldPositions[descendantParent]
					+ Vector3.Transform(pose.LocalPosition, rotation);
			}
		}
	}
}
