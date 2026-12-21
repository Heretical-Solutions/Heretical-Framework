using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Locators;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.IK;

using HereticalSolutions.Math;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Order-40 pass: locator correction / re-anchoring (architecture doc
	/// §8.1) — during a configured window the target chain's effector
	/// tracks a target locator (the grenade-from-belt case: the hand lands
	/// on the belt pouch while the source hand holds the grenade).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Per frame, when the frame time lies within
	/// [<see cref="LocatorCorrectionConfig.Start"/>−Blend,
	/// <see cref="LocatorCorrectionConfig.End"/>+Blend]:
	/// </para>
	/// <list type="number">
	/// <item>
	/// <description>The source tracking locator's world transform is
	/// evaluated from the SOURCE pose (reported in the metrics as the
	/// world gap being corrected).</description>
	/// </item>
	/// <item>
	/// <description>The target locator's world transform is evaluated from
	/// the target scratch world arrays (the preceding passes' output — the
	/// pass honors the <see cref="IPass"/> world-data contract and never
	/// re-evaluates the target pose).</description>
	/// </item>
	/// <item>
	/// <description>The target locator's world position becomes the IK
	/// goal (plus its world rotation when
	/// <see cref="LocatorCorrectionConfig.MatchRotation"/>) and the
	/// configured target chain is solved via IK. Unreachable goals are
	/// clamped by the solver — the correction lands as close as the chain
	/// reaches.</description>
	/// </item>
	/// <item>
	/// <description>The goal is blended against the un-solved FK effector
	/// position by the window envelope: 0 outside, smoothstep ramps to 1
	/// over Blend seconds at both edges, 1 inside the full window — so the
	/// corrected effector moves continuously (no pops at the window
	/// edges).</description>
	/// </item>
	/// </list>
	/// <para>
	/// The chain joints are every chain bone except the effector; the
	/// effector's position is the chain's end-effector point. The IK
	/// root-frame contract (see
	/// <see cref="ForwardKinematics.Evaluate"/>):
	/// <see cref="IKChainState.RootPosition"/> is the chain root bone's
	/// world position and <see cref="IKChainState.RootRotation"/> is the
	/// world rotation of the chain root's PARENT (identity for a
	/// parentless root) — never the root's own world rotation, which would
	/// double-count it.
	/// </para>
	/// <para>
	/// When <see cref="LocatorCorrectionConfig.MatchRotation"/> is set the
	/// solver's rotation goal is fed the rotation that lands the EFFECTOR
	/// bone's frame (IK's rotation step drives the last joint, so the
	/// goal is pre-multiplied by the inverse of the effector's local
	/// rotation, which the solve does not modify).
	/// </para>
	/// <para>
	/// Locator definitions are resolved per frame through
	/// <see cref="LocatorCorrectionConfig.Locators"/>; the target chain is
	/// resolved once and cached per retarget context and config instance
	/// (mutating config fields in place is not observed for the structural
	/// data — assign a fresh config; mirroring the
	/// <see cref="ChainFillPass"/> cache contract). Missing locator
	/// definitions, missing dynamic locator data, and invalid chains are
	/// skipped with a metric, never an exception.
	/// </para>
	/// <para>
	/// Hosts supply dynamic locator world data (e.g. a scene-driven belt
	/// pouch) through <see cref="DynamicProvider"/>; per-frame overrides
	/// recorded in <see cref="PassContext.DynamicOverrides"/> win over it.
	/// </para>
	/// </remarks>
	public sealed class LocatorCorrectionPass : IPass
	{
		// Cached resolved chain (rebuilt when the retarget context or the
		// config instance changes).
		private struct ChainCache
		{
			public bool Valid;

			public string Label;

			public int[] BoneIndices;

			public int JointCount;

			public int EffectorIndex;

			public int RootParentIndex;

			public Quaternion[] RestLocals;

			public float[] Lengths;

			public Vector3[] BoneDirectionsLocal;

			public IIKSolver Solver;
		}

		private readonly PoseDrivenLocatorResolver _resolver =
			new PoseDrivenLocatorResolver();

		private ChainCache _chain;

		private RetargetContext _preparedFor;

		private LocatorCorrectionConfig _cachedConfig;

		private PassContext _wiredContext;

		/// <summary>
		/// Creates the pass with default settings.
		/// </summary>
		public LocatorCorrectionPass()
		{
			Config = new LocatorCorrectionConfig();
		}

		/// <inheritdoc/>
		public string Name
		{
			get => "Locator Correction";
		}

		/// <inheritdoc/>
		public bool Enabled { get; set; } = true;

		/// <inheritdoc/>
		public int Order
		{
			get => 40;
		}

		/// <summary>
		/// Pass settings (see <see cref="LocatorCorrectionConfig"/>).
		/// </summary>
		public LocatorCorrectionConfig Config { get; }

		/// <summary>
		/// The locator resolver the pass evaluates with (hosts may replace
		/// its provider flow; <see cref="DynamicProvider"/> is the simpler
		/// hook).
		/// </summary>
		public PoseDrivenLocatorResolver Resolver
		{
			get => _resolver;
		}

		/// <summary>
		/// Host-supplied dynamic locator world data
		/// (<c>(locatorId, frame) → (worldPosition, worldRotation)</c>, or
		/// <c>null</c> when unavailable). Consulted AFTER
		/// <see cref="PassContext.DynamicOverrides"/>.
		/// </summary>
		public Func<string, int, (Vector3 Position, Quaternion Rotation)?> DynamicProvider { get; set; }

		/// <inheritdoc/>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="ctx"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The config declares a chain but the context carries no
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

			LocatorCorrectionConfig config = Config;

			if (config.ChainBoneIds == null
				|| config.ChainBoneIds.Length < 2)
			{
				return;
			}

			if (ctx.SolverFactory == null)
			{
				throw new InvalidOperationException(
					"LocatorCorrectionPass requires an IKSolverFactory on " +
					"the PassContext (the config declares an IK chain).");
			}

			if (!ReferenceEquals(_preparedFor, retarget)
				|| !ReferenceEquals(_cachedConfig, config))
			{
				BuildCache(ctx, retarget);
			}

			if (!_chain.Valid)
			{
				return;
			}

			EnsureResolverWiring(ctx);

			float time = ctx.FrameTime;

			float envelope = Envelope(
				time,
				config.Start,
				config.End,
				config.Blend);

			if (envelope <= 0f)
			{
				// Outside the blended window: the FK result is untouched.
				return;
			}

			LocatorSet locators = config.Locators;

			LocatorDefinition trackingDef =
				locators?.Find(config.SourceTrackingLocatorId);

			LocatorDefinition targetDef =
				locators?.Find(config.TargetLocatorId);

			if (trackingDef == null || targetDef == null)
			{
				ctx.Metrics.Append(
					Name,
					_chain.Label + ".Skipped",
					"locator definition missing");

				return;
			}

			// Dynamic locators without host data: skip the frame with a
			// metric instead of tripping the resolver's exception.
			if ((trackingDef.IsDynamic
					&& !_resolver.TryProvideDynamic(
						trackingDef.Id, ctx.FrameIndex, out _, out _))
				|| (targetDef.IsDynamic
					&& !_resolver.TryProvideDynamic(
						targetDef.Id, ctx.FrameIndex, out _, out _)))
			{
				ctx.Metrics.Append(
					Name,
					_chain.Label + ".Skipped",
					"dynamic locator data missing");

				return;
			}

			SkeletonModel source = retarget.Source;
			SkeletonModel target = retarget.Target;

			PoseState targetPose = retarget.TargetPose;

			Vector3[] targetWorldPositions = retarget.TargetWorldPositions;
			Quaternion[] targetWorldRotations = retarget.TargetWorldRotations;

			// (1) The source tracking locator from the source pose (the
			// world gap being corrected — metrics).
			retarget.SourcePose.EvaluateWorld();

			_resolver.Evaluate(
				trackingDef,
				source,
				retarget.SourcePose,
				ctx.FrameIndex,
				out Vector3 trackingPosition,
				out Quaternion _);

			// (2) The target locator from the target scratch worlds (the
			// pass contract: no fresh target FK).
			_resolver.EvaluateFromWorlds(
				targetDef,
				target,
				targetWorldPositions,
				targetWorldRotations,
				ctx.FrameIndex,
				out Vector3 goalPosition,
				out Quaternion goalRotation);

			int effectorIndex = _chain.EffectorIndex;

			// (3) Blend the goal against the un-solved FK effector by the
			// window envelope.
			Vector3 fkPosition = targetWorldPositions[effectorIndex];

			Vector3 blendedGoal = Vector3.Lerp(
				fkPosition,
				goalPosition,
				envelope);

			IKGoal goal;

			bool hasPole = config.PolePosition.HasValue;

			if (config.MatchRotation)
			{
				// Land the EFFECTOR bone's frame: IK's rotation step
				// drives the last JOINT, so pre-multiply by the inverse of
				// the effector's local rotation (untouched by the solve).
				Quaternion blendedEffectorRotation = SlerpShortest(
					targetWorldRotations[effectorIndex],
					goalRotation,
					envelope);

				Quaternion effectorLocal = Quaternion.Normalize(
					targetPose.Local[effectorIndex].LocalRotation);

				Quaternion jointRotationGoal = Quaternion.Normalize(
					blendedEffectorRotation
					* Quaternion.Inverse(effectorLocal));

				goal = new IKGoal
				{
					Position = blendedGoal,
					HasRotationGoal = true,
					Rotation = jointRotationGoal,
					RotationWeight = 1f,
					HasPole = hasPole,
					PolePosition = hasPole
						? config.PolePosition.Value
						: Vector3.Zero
				};
			}
			else if (hasPole)
			{
				goal = IKGoal.PositionAndPole(
					blendedGoal,
					config.PolePosition.Value);
			}
			else
			{
				goal = IKGoal.PositionOnly(blendedGoal);
			}

			// (4) Solve the chain (root-frame contract: RootRotation is the
			// chain root's PARENT world rotation — see class remarks).
			int jointCount = _chain.JointCount;

			Quaternion[] localRotations = ctx.GetQuaternionScratch(jointCount);

			for (int k = 0; k < jointCount; k++)
			{
				localRotations[k] = Quaternion.Normalize(
					targetPose.Local[_chain.BoneIndices[k]].LocalRotation);
			}

			var state = new IKChainState
			{
				RootPosition = targetWorldPositions[_chain.BoneIndices[0]],
				RootRotation = _chain.RootParentIndex >= 0
					? targetWorldRotations[_chain.RootParentIndex]
					: Quaternion.Identity,
				RestLocalRotations = _chain.RestLocals,
				LocalRotations = localRotations,
				Lengths = _chain.Lengths,
				Constraints = GetFreeConstraints(jointCount),
				BoneDirectionsLocal = _chain.BoneDirectionsLocal
			};

			bool solved = _chain.Solver.Solve(
				ref state,
				in goal,
				IKSolveSettings.Default);

			// Write the solved joint locals back, then publish the worlds
			// of the chain and of everything below the effector.
			for (int k = 0; k < jointCount; k++)
			{
				BonePose pose = targetPose.Local[_chain.BoneIndices[k]];

				pose.LocalRotation = Quaternion.Normalize(localRotations[k]);

				targetPose.SetLocal(_chain.BoneIndices[k], pose);
			}

			RefreshChainWorlds(
				target,
				targetPose,
				_chain.BoneIndices,
				targetWorldPositions,
				targetWorldRotations);

			ctx.Metrics.Append(
				Name,
				_chain.Label + ".Solved",
				solved ? 1f : 0f);

			ctx.Metrics.Append(
				Name,
				_chain.Label + ".Iterations",
				_chain.Solver.LastIterationCount);

			ctx.Metrics.Append(
				Name,
				_chain.Label + ".GoalDistance",
				Vector3.Distance(
					targetWorldPositions[effectorIndex],
					goalPosition));

			ctx.Metrics.Append(
				Name,
				_chain.Label + ".SourceLocatorDistance",
				Vector3.Distance(trackingPosition, goalPosition));

			ctx.Metrics.Append(
				Name,
				_chain.Label + ".Envelope",
				envelope);
		}

		// Wires the resolver's provider once per context: context overrides
		// (e.g. the grip alignment pass's adjusted weapon transforms) win
		// over the host-supplied dynamic provider.
		private void EnsureResolverWiring(PassContext ctx)
		{
			if (ReferenceEquals(_wiredContext, ctx))
			{
				return;
			}

			PassContext captured = ctx;

			_resolver.DynamicLocatorTrackProvider = (id, frame) =>
			{
				if (captured.DynamicOverrides.TryGetValue(
					id,
					out (Vector3 Position, Quaternion Rotation) trs))
				{
					return trs;
				}

				return DynamicProvider?.Invoke(id, frame);
			};

			_wiredContext = ctx;
		}

		// Resolves and validates the target chain once per retarget context
		// and config instance; invalid chains record a metric and disable
		// the pass.
		private void BuildCache(PassContext ctx, RetargetContext retarget)
		{
			_chain = default;

			_preparedFor = retarget;

			_cachedConfig = Config;

			LocatorCorrectionConfig config = Config;

			string[] chainIds = config.ChainBoneIds;

			string label = chainIds[chainIds.Length - 1];

			SkeletonModel target = retarget.Target;

			BoneDefinition[] targetBones = target.Bones;

			int boneCount = chainIds.Length;

			var indices = new int[boneCount];

			for (int i = 0; i < boneCount; i++)
			{
				indices[i] = target.IndexOf(chainIds[i]);

				if (indices[i] < 0)
				{
					ctx.Metrics.Append(
						Name,
						label + ".Skipped",
						"unresolved target bone '" + chainIds[i] + "'");

					return;
				}

				if (i > 0
					&& targetBones[indices[i]].ParentIndex != indices[i - 1])
				{
					ctx.Metrics.Append(
						Name,
						label + ".Skipped",
						"target chain is not a contiguous parent-child run");

					return;
				}
			}

			// The effector is the last chain bone; an explicit
			// EffectorBoneId must match it.
			if (!string.IsNullOrEmpty(config.EffectorBoneId)
				&& config.EffectorBoneId != label)
			{
				ctx.Metrics.Append(
					Name,
					label + ".Skipped",
					"effector bone id '" + config.EffectorBoneId +
					"' is not the last chain bone");

				return;
			}

			if (config.Start > config.End)
			{
				ctx.Metrics.Append(
					Name,
					label + ".Skipped",
					"correction window start is after its end");

				return;
			}

			int jointCount = boneCount - 1;

			var restLocals = new Quaternion[jointCount];
			var lengths = new float[jointCount];
			var directions = new Vector3[jointCount];

			for (int k = 0; k < jointCount; k++)
			{
				int boneIndex = indices[k];

				restLocals[k] = Quaternion.Normalize(
					targetBones[boneIndex].RestLocalRotation);

				Quaternion restWorld = target.RestWorldRotations[boneIndex];

				Vector3 offset =
					target.RestWorldPositions[indices[k + 1]]
					- target.RestWorldPositions[boneIndex];

				lengths[k] = offset.Length();

				directions[k] = lengths[k] > NumericsHelpers.EPSILON
					? Vector3.Normalize(
						Vector3.Transform(
							offset,
							Quaternion.Inverse(restWorld)))
					: Vector3.UnitZ;
			}

			_chain = new ChainCache
			{
				Valid = true,
				Label = label,
				BoneIndices = indices,
				JointCount = jointCount,
				EffectorIndex = indices[boneCount - 1],
				RootParentIndex = targetBones[indices[0]].ParentIndex,
				RestLocals = restLocals,
				Lengths = lengths,
				BoneDirectionsLocal = directions,
				Solver = CreateSolver(
					ctx.SolverFactory,
					config.Solver,
					jointCount)
			};
		}

		/// <summary>
		/// The window envelope: 0 outside
		/// [start−blend, end+blend], smoothstep ramps to 1 over the blend
		/// zones, 1 inside [start, end]. A non-positive blend is a hard
		/// cut.
		/// </summary>
		internal static float Envelope(
			float time,
			float start,
			float end,
			float blend)
		{
			if (time < start - blend || time > end + blend)
			{
				return 0f;
			}

			if (blend <= 0f)
			{
				return time >= start && time <= end ? 1f : 0f;
			}

			if (time < start)
			{
				return Smoothstep((time - (start - blend)) / blend);
			}

			if (time > end)
			{
				return Smoothstep(1f - (time - end) / blend);
			}

			return 1f;
		}

		// Smoothstep with exact plateaus: inputs within 1e-6 of 0/1 snap to
		// the plateau (frame times on a float frame grid land a hair off
		// the nominal ramp ends — e.g. 14/30 − 11/30 = 0.099999994 — and
		// the envelope plateaus must be exact for full-pin logic and
		// metrics).
		internal static float Smoothstep(float t)
		{
			t = NumericsHelpers.Clamp01(t);

			if (t <= 1e-6f)
			{
				return 0f;
			}

			if (t >= 1f - 1e-6f)
			{
				return 1f;
			}

			return t * t * (3f - 2f * t);
		}

		// Shortest-path slerp (System.Numerics.Slerp is not sign-stable:
		// hemisphere-normalize first, mirroring TwistBoneFollowPass).
		internal static Quaternion SlerpShortest(
			Quaternion from,
			Quaternion to,
			float weight)
		{
			if (Quaternion.Dot(from, to) < 0f)
			{
				to = new Quaternion(-to.X, -to.Y, -to.Z, -to.W);
			}

			return Quaternion.Normalize(
				Quaternion.Slerp(from, to, NumericsHelpers.Clamp01(weight)));
		}

		// §7.0 solver selection (mirrors ChainFillPass): Auto resolves to
		// TwoBone when the chain has exactly 2 joints, FABRIK otherwise.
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

		// Recomputes the world transforms of the chain bones (effector
		// included) from the locals just written, then refreshes every
		// descendant of the effector so nothing below the chain reads stale
		// worlds (mirrors ChainFillPass).
		internal static void RefreshChainWorlds(
			SkeletonModel target,
			PoseState targetPose,
			int[] boneIndices,
			Vector3[] targetWorldPositions,
			Quaternion[] targetWorldRotations)
		{
			BoneDefinition[] targetBones = target.Bones;

			int rootIndex = boneIndices[0];

			int rootParent = targetBones[rootIndex].ParentIndex;

			Quaternion parentRotation = rootParent >= 0
				? targetWorldRotations[rootParent]
				: Quaternion.Identity;

			Vector3 parentPosition = rootParent >= 0
				? targetWorldPositions[rootParent]
				: Vector3.Zero;

			int effectorIndex = boneIndices[boneIndices.Length - 1];

			for (int k = 0; k < boneIndices.Length; k++)
			{
				int boneIndex = boneIndices[k];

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

			foreach (int descendant in target.Descendants(effectorIndex))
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
