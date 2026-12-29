using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.IK;
using HereticalSolutions.Math;

namespace HereticalSolutions.CharacterAnimation
{
	/// <summary>
	/// The unified character animator: the orchestration implementation of
	/// <see cref="ICharacterAnimator"/> that composes the three animation
	/// capability families into one per-frame pipeline over one
	/// <see cref="SkeletonModel"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Per <see cref="Evaluate"/>, the pipeline runs:
	/// </para>
	/// <list type="number">
	/// <item>
	/// <description>
	/// <strong>Skeletal.</strong> The <see cref="ClipSource"/> samples the clip
	/// into the constraint stage's source pose (an Ozz-backed
	/// <see cref="OzzClipSampler"/> in production).
	/// </description>
	/// </item>
	/// <item>
	/// <description>
	/// <strong>Constraint.</strong> The source pose is copied into the target
	/// pose, the retarget world scratch is FK-refreshed (the constraint passes
	/// read it), and the configured <see cref="IPass"/> pipeline runs over the
	/// shared skeleton (source == target, identity mapping — the clip is already
	/// on the character's skeleton, so no FK retarget transfer is applied, which
	/// would otherwise pin non-hips translations to rest).
	/// </description>
	/// </item>
	/// <item>
	/// <description>
	/// <strong>Runtime IK.</strong> Each enabled <see cref="CharacterIkTarget"/>
	/// builds an <see cref="IKChainState"/> from the constrained pose (the same
	/// chain convention the AnimationRetargeting foot-plant/chain-fill passes
	/// use), solves it with the selected <see cref="IIKSolver"/>, and writes the
	/// solved joint rotations back, blended by the target's weight.
	/// </description>
	/// </item>
	/// </list>
	/// <para>
	/// The final <see cref="Pose"/> is the target pose: bone-local transforms
	/// after constraints + IK, and forward-kinematics world transforms for the
	/// engine to skin. Solvers are created once from the injected
	/// <see cref="IKSolverFactory"/> and reused (they are stateless); IK scratch
	/// arrays are pooled across frames so a steady-state evaluation is
	/// allocation-free.
	/// </para>
	/// </remarks>
	public sealed class CharacterAnimator : ICharacterAnimator
	{
		private readonly SkeletonModel _skeleton;

		private readonly IAnimationSampler _clipSource;

		private readonly RetargetContext _retarget;

		private readonly PassPipeline _pipeline;

		private readonly List<CharacterIkTarget> _ikTargets =
			new List<CharacterIkTarget>();

		private readonly IKSolverFactory _solverFactory;

		private readonly IKSolveSettings _solveSettings = IKSolveSettings.Default;

		private readonly IIKSolver _fabrik;

		private readonly IIKSolver _twoBone;

		private readonly IIKSolver _ccd;

		private readonly IIKSolver _dls;

		private readonly IIKSolver _gradientDescent;

		private int[] _scratchBoneIndices;

		private Quaternion[] _scratchLocalRotations;

		private Quaternion[] _scratchRestLocals;

		private float[] _scratchLengths;

		private Vector3[] _scratchDirections;

		private IKJointConstraint[] _scratchConstraints;

		/// <summary>
		/// Creates a unified character animator.
		/// </summary>
		/// <param name="skeleton">
		/// The shared skeleton (from an <see cref="OzzSkeletonBridge"/> or any
		/// <see cref="SkeletonFactory"/>); must have at least one bone.
		/// </param>
		/// <param name="clipSource">
		/// The skeletal clip source (an <see cref="OzzClipSampler"/> in
		/// production).
		/// </param>
		/// <param name="constraintPasses">
		/// The AnimationRetargeting constraint passes to run over the sampled
		/// result; <c>null</c> or empty runs no constraint passes. Passes are
		/// ordered ascending by <see cref="IPass.Order"/> by the pipeline.
		/// </param>
		/// <param name="solverFactory">
		/// The IK solver factory used both by IK-solving constraint passes (via
		/// the pass context) and by the runtime IK leg.
		/// </param>
		/// <param name="settings">
		/// Optional retarget settings for the constraint stage; a default
		/// <see cref="RetargetSettings"/> is used when <c>null</c>.
		/// </param>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="skeleton"/>, <paramref name="clipSource"/>, or
		/// <paramref name="solverFactory"/> is <c>null</c>.
		/// </exception>
		public CharacterAnimator(
			SkeletonModel skeleton,
			IAnimationSampler clipSource,
			IEnumerable<IPass> constraintPasses,
			IKSolverFactory solverFactory,
			RetargetSettings settings = null)
		{
			_skeleton = skeleton ?? throw new ArgumentNullException(nameof(skeleton));
			_clipSource = clipSource ?? throw new ArgumentNullException(nameof(clipSource));
			_solverFactory = solverFactory ?? throw new ArgumentNullException(nameof(solverFactory));

			_retarget = new RetargetContext
			{
				Source = _skeleton,
				Target = _skeleton,
				SourcePose = new PoseState(_skeleton),
				TargetPose = new PoseState(_skeleton),
				Mapping = BuildIdentityMapping(_skeleton),
				Settings = settings ?? new RetargetSettings()
			};

			_retarget.Prepare();

			var context = new PassContext(_retarget, _solverFactory);

			_pipeline = new PassPipeline(context);

			if (constraintPasses != null)
			{
				foreach (IPass pass in constraintPasses)
				{
					_pipeline.Add(pass);
				}
			}

			_retarget.SourcePose.CaptureRestFrom(_skeleton);
			_retarget.TargetPose.CaptureRestFrom(_skeleton);

			_fabrik = _solverFactory.CreateFabrik();
			_twoBone = _solverFactory.CreateTwoBone();
			_ccd = _solverFactory.CreateCcd();
			_dls = _solverFactory.CreateDampedLeastSquares();
			_gradientDescent = _solverFactory.CreateGradientDescent();
		}

		/// <inheritdoc/>
		public SkeletonModel Skeleton
		{
			get => _skeleton;
		}

		/// <inheritdoc/>
		public IAnimationSampler ClipSource
		{
			get => _clipSource;
		}

		/// <inheritdoc/>
		public PoseState Pose
		{
			get => _retarget.TargetPose;
		}

		/// <inheritdoc/>
		public IReadOnlyList<CharacterIkTarget> IkTargets
		{
			get => _ikTargets;
		}

		/// <summary>
		/// The constraint stage's pass context — the escape hatch hosts use for
		/// per-frame configuration the contract does not model (dynamic locator
		/// overrides, a recorded <see cref="SampledTrack"/> for track-driven
		/// constraint passes, frame coordinates).
		/// </summary>
		public PassContext ConstraintContext
		{
			get => _pipeline.Context;
		}

		/// <summary>
		/// The constraint pass pipeline (the passes run over the sampled result
		/// each <see cref="Evaluate"/>).
		/// </summary>
		public PassPipeline ConstraintPipeline
		{
			get => _pipeline;
		}

		/// <inheritdoc/>
		public void SetIkTarget(CharacterIkTarget target)
		{
			if (target == null)
			{
				throw new ArgumentNullException(nameof(target));
			}

			if (string.IsNullOrEmpty(target.Label))
			{
				throw new ArgumentException(
					"The IK target label must be non-empty.",
					nameof(target));
			}

			if (target.ChainBoneIds == null || target.ChainBoneIds.Length < 2)
			{
				throw new ArgumentException(
					"The IK target chain must declare at least two bone ids.",
					nameof(target));
			}

			// Fail fast at registration: resolve + validate the chain now so a
			// typo'd bone id or a broken chain is a construction-time error, not
			// a silently-skipped frame later.
			if (!TryResolveChain(target, out _, out _, out _))
			{
				throw new ArgumentException(
					$"The IK target '{target.Label}' chain does not resolve to a " +
					$"contiguous parent-child run of existing bones.",
					nameof(target));
			}

			for (int i = 0; i < _ikTargets.Count; i++)
			{
				if (string.Equals(_ikTargets[i].Label, target.Label, StringComparison.Ordinal))
				{
					_ikTargets[i] = target;
					return;
				}
			}

			_ikTargets.Add(target);
		}

		/// <inheritdoc/>
		public bool RemoveIkTarget(string label)
		{
			for (int i = 0; i < _ikTargets.Count; i++)
			{
				if (string.Equals(_ikTargets[i].Label, label, StringComparison.Ordinal))
				{
					_ikTargets.RemoveAt(i);
					return true;
				}
			}

			return false;
		}

		/// <inheritdoc/>
		public void Evaluate(float time)
		{
			// Leg 1 — skeletal: sample the clip into the constraint stage's
			// source pose and FK-evaluate it (constraint passes read the source
			// world rotations).
			_clipSource.Sample(time, _skeleton, _retarget.SourcePose);

			_retarget.SourcePose.EvaluateWorld();

			// Leg 2 — constraint: seed the target pose from the source, refresh
			// the retarget world scratch, and run the pass pipeline.
			SeedTargetFromSource();

			_pipeline.Context.FrameTime = time;
			_pipeline.Context.FrameIndex = (int)(time * _clipSource.FrameRate);

			_pipeline.ApplyFrame();

			// Leg 3 — runtime IK: solve each enabled target against the
			// constrained pose.
			RunIkStage();

			// Final: ensure the output pose's world transforms are current.
			_retarget.TargetPose.EvaluateWorld();

			RefreshWorldScratch();
		}

		private void SeedTargetFromSource()
		{
			PoseState targetPose = _retarget.TargetPose;

			BonePose[] sourceLocal = _retarget.SourcePose.Local;

			int boneCount = _skeleton.BoneCount;

			for (int i = 0; i < boneCount; i++)
			{
				targetPose.SetLocal(i, sourceLocal[i]);
			}

			targetPose.EvaluateWorld();

			RefreshWorldScratch();
		}

		private void RunIkStage()
		{
			PoseState targetPose = _retarget.TargetPose;

			targetPose.EvaluateWorld();

			Vector3[] worldPositions = targetPose.WorldPositions;

			Quaternion[] worldRotations = targetPose.WorldRotations;

			BoneDefinition[] bones = _skeleton.Bones;

			for (int t = 0; t < _ikTargets.Count; t++)
			{
				CharacterIkTarget target = _ikTargets[t];

				if (!target.Enabled)
				{
					continue;
				}

				if (!TryResolveChain(target, out int[] boneIndices, out int jointCount, out int rootParentIndex))
				{
					continue;
				}

				EnsureScratch(boneIndices.Length);

				// Rest geometry (invariant; mirrors the foot-plant/chain-fill
				// convention): joint k's rest local rotation, the rest length of
				// bone k, and bone k's rest direction in joint k's rest frame.
				for (int k = 0; k < jointCount; k++)
				{
					int boneIndex = boneIndices[k];

					_scratchRestLocals[k] = Quaternion.Normalize(
						bones[boneIndex].RestLocalRotation);

					Vector3 offset = _skeleton.RestWorldPositions[boneIndices[k + 1]]
						- _skeleton.RestWorldPositions[boneIndex];

					_scratchLengths[k] = offset.Length();

					Quaternion restWorld = _skeleton.RestWorldRotations[boneIndex];

					_scratchDirections[k] = _scratchLengths[k] > NumericsHelpers.EPSILON
						? Vector3.Normalize(
							Vector3.Transform(offset, Quaternion.Inverse(restWorld)))
						: Vector3.UnitZ;

					_scratchConstraints[k] = IKJointConstraint.Free;
				}

				// Current joint locals (the constrained result) seed the chain.
				for (int k = 0; k < jointCount; k++)
				{
					_scratchLocalRotations[k] = Quaternion.Normalize(
						targetPose.Local[boneIndices[k]].LocalRotation);
				}

				var state = new IKChainState
				{
					RootPosition = worldPositions[boneIndices[0]],
					RootRotation = rootParentIndex >= 0
						? worldRotations[rootParentIndex]
						: Quaternion.Identity,
					RestLocalRotations = _scratchRestLocals,
					LocalRotations = _scratchLocalRotations,
					Lengths = _scratchLengths,
					Constraints = _scratchConstraints,
					BoneDirectionsLocal = _scratchDirections
				};

				IKGoal goal = BuildGoal(target);

				IIKSolver solver = CreateSolver(target.Solver, jointCount);

				solver.Solve(ref state, in goal, _solveSettings);

				// Write the solved joint rotations back, blended by weight
				// (1 = full solve, 0 = untouched, in between slerps toward the
				// constrained result).
				float weight = NumericsHelpers.Clamp01(target.Weight);

				for (int k = 0; k < jointCount; k++)
				{
					Quaternion original = Quaternion.Normalize(
						targetPose.Local[boneIndices[k]].LocalRotation);

					Quaternion solved = Quaternion.Normalize(
						_scratchLocalRotations[k]);

					Quaternion blended = weight >= 1f
						? solved
						: Quaternion.Slerp(original, solved, weight);

					BonePose pose = targetPose.Local[boneIndices[k]];

					pose.LocalRotation = blended;

					targetPose.SetLocal(boneIndices[k], pose);
				}

				// Refresh the pose + scratch so subsequent targets (and the final
				// world evaluation) see this solve.
				targetPose.EvaluateWorld();

				RefreshWorldScratch();
			}
		}

		private IKGoal BuildGoal(CharacterIkTarget target)
		{
			var goal = new IKGoal
			{
				Position = target.GoalPosition
			};

			if (target.HasRotationGoal)
			{
				goal.HasRotationGoal = true;
				goal.Rotation = target.GoalRotation;
				goal.RotationWeight = target.RotationGoalWeight;
			}

			if (target.HasPole)
			{
				goal.HasPole = true;
				goal.PolePosition = target.PolePosition;
			}

			return goal;
		}

		private IIKSolver CreateSolver(EChainSolver selection, int jointCount)
		{
			switch (selection)
			{
				case EChainSolver.TwoBone:
					return _twoBone;

				case EChainSolver.Fabrik:
					return _fabrik;

				case EChainSolver.Dls:
					return _dls;

				case EChainSolver.Ccd:
					return _ccd;

				case EChainSolver.GradientDescent:
					return _gradientDescent;

				case EChainSolver.Auto:
				default:
					return jointCount == 2 ? _twoBone : _fabrik;
			}
		}

		// Resolves the target's chain bone ids to skeleton indices and validates
		// the contiguous parent-child run, mirroring the foot-plant pass's chain
		// checks. jointCount is the run length minus one (the last bone is the
		// end effector); rootParentIndex is the first chain bone's parent.
		private bool TryResolveChain(
			CharacterIkTarget target,
			out int[] boneIndices,
			out int jointCount,
			out int rootParentIndex)
		{
			boneIndices = null;
			jointCount = 0;
			rootParentIndex = -1;

			string[] chainBoneIds = target.ChainBoneIds;

			if (chainBoneIds == null || chainBoneIds.Length < 2)
			{
				return false;
			}

			BoneDefinition[] bones = _skeleton.Bones;

			int chainLength = chainBoneIds.Length;

			if (_scratchBoneIndices == null || _scratchBoneIndices.Length < chainLength)
			{
				_scratchBoneIndices = new int[chainLength];
			}

			int[] indices = _scratchBoneIndices;

			for (int i = 0; i < chainLength; i++)
			{
				indices[i] = _skeleton.IndexOf(chainBoneIds[i]);

				if (indices[i] < 0)
				{
					return false;
				}

				if (i > 0 && bones[indices[i]].ParentIndex != indices[i - 1])
				{
					return false;
				}
			}

			boneIndices = indices;
			jointCount = indices.Length - 1;
			rootParentIndex = bones[indices[0]].ParentIndex;

			return true;
		}

		private void EnsureScratch(int chainLength)
		{
			int jointCount = chainLength - 1;

			if (_scratchLocalRotations == null || _scratchLocalRotations.Length < jointCount)
			{
				_scratchLocalRotations = new Quaternion[jointCount];
				_scratchRestLocals = new Quaternion[jointCount];
				_scratchLengths = new float[jointCount];
				_scratchDirections = new Vector3[jointCount];
				_scratchConstraints = new IKJointConstraint[jointCount];
			}
		}

		private void RefreshWorldScratch()
		{
			PoseState targetPose = _retarget.TargetPose;

			int boneCount = _skeleton.BoneCount;

			Array.Copy(targetPose.WorldPositions, _retarget.TargetWorldPositions, boneCount);

			Array.Copy(targetPose.WorldRotations, _retarget.TargetWorldRotations, boneCount);
		}

		// The constraint stage runs source == target over the same skeleton, so
		// the mapping is the identity (every bone maps to itself); the passes
		// that read the mapping see a complete, unambiguous association.
		private static BoneMappingProfile BuildIdentityMapping(SkeletonModel skeleton)
		{
			var profile = new BoneMappingProfile
			{
				Name = "identity",
				Entries = new BoneMappingEntry[skeleton.BoneCount]
			};

			BoneDefinition[] bones = skeleton.Bones;

			for (int i = 0; i < bones.Length; i++)
			{
				profile.Entries[i] = new BoneMappingEntry
				{
					SourceBoneId = bones[i].Id,
					TargetBoneId = bones[i].Id,
					Confidence = EMappingConfidence.Manual,
					Weight = 1f
				};
			}

			return profile;
		}
	}
}