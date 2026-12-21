using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.IK;

using HereticalSolutions.Math;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Order-60 pass: foot plant (architecture doc §7, order 60) —
	/// contact intervals are derived from the SOURCE foot track and the
	/// target foot is pinned via IK during each interval, with the pin's
	/// horizontal position optionally scaled by the target/source
	/// leg-length ratio (stride scaling) and blended in/out over
	/// <see cref="FootPlantPassConfig.PlantBlend"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Cache build (once per retarget context + config + track instance):
	/// per foot, the source foot's world positions are computed for every
	/// frame of the track (a private scratch pose over the source
	/// skeleton), contact frames are detected as (foot height −
	/// <see cref="FootPlantPassConfig.GroundHeight"/>) &lt;
	/// <see cref="FootPlantPassConfig.ContactHeightThreshold"/> AND
	/// horizontal speed (backward frame difference × frame rate) &lt;
	/// <see cref="FootPlantPassConfig.ContactVelocityThreshold"/>, maximal
	/// contact runs become plant intervals, and the pin position is the
	/// source foot's world position at the contact-start frame — XZ scaled
	/// about the source root bone's XZ by the leg-length ratio when
	/// <see cref="FootPlantPassConfig.ScaleStride"/> is set, Y kept. The
	/// leg ratio comes from the skeletons' rest FK: the sum of the target
	/// leg chain's bone lengths divided by the same sum over the source
	/// side (the source chain is the same number of links walked up from
	/// the source foot; if the walk runs out of ancestors, the ratio falls
	/// back to 1 with a metric).
	/// </para>
	/// <para>
	/// Per frame, per foot: find the plant interval covering the frame
	/// time; the pin envelope ramps 0→1 over the interval's first
	/// PlantBlend seconds and 1→0 over its last (smoothstep; the full pin
	/// holds between; intervals shorter than 2·PlantBlend never reach full
	/// weight). The IK goal is the pin position blended against the
	/// un-solved FK foot position by the envelope; the leg chain is solved
	/// via IK (root-frame contract per <see cref="LocatorCorrectionPass"/>)
	/// and the solved locals are written back. Outside intervals the FK
	/// result is untouched.
	/// </para>
	/// <para>
	/// Metrics per frame while a foot is planted (envelope &gt; 0):
	/// <c>foot.&lt;id&gt;.Skate</c> — the running mean of the foot's
	/// frame-to-frame horizontal drift across full-pin frames (the mean
	/// horizontal displacement of the foot during plant intervals,
	/// post-pass; ≈ 0 with a successful pin) — and
	/// <c>foot.&lt;id&gt;.Envelope</c>. Run state (the running mean and the
	/// last full-pin position) resets when a new track run starts
	/// (frame 0), so the pass leaks no state between two track runs.
	/// </para>
	/// <para>
	/// Requires <see cref="PassContext.Track"/>: contact detection consumes
	/// the source track, so without a track run the pass is a no-op.
	/// </para>
	/// </remarks>
	public sealed class FootPlantPass : IPass
	{
		// One plant interval, in seconds, with its precomputed pin.
		private struct PlantInterval
		{
			public float StartTime;

			public float EndTime;

			public Vector3 PinPosition;
		}

		// Cached per-foot resolved data.
		private struct FootCache
		{
			public bool Valid;

			public string Label;

			public int SourceFootIndex;

			public int[] BoneIndices;

			public int JointCount;

			public int FootIndex;

			public int RootParentIndex;

			public Quaternion[] RestLocals;

			public float[] Lengths;

			public Vector3[] BoneDirectionsLocal;

			public IIKSolver Solver;

			public Vector3? Pole;

			public PlantInterval[] Intervals;

			// Run state (reset at frame 0 of every track run).
			public bool HasLastFullPinPosition;

			public Vector3 LastFullPinPosition;

			public float SkateRunningMean;

			public int SkateSampleCount;
		}

		private FootCache[] _feet;

		private RetargetContext _preparedFor;

		private FootPlantPassConfig _cachedConfig;

		private Animation.SampledTrack _cachedTrack;

		// Scratch pose over the source skeleton, reused across cache builds.
		private PoseState _scratchSourcePose;

		private SkeletonModel _scratchSourcePoseSkeleton;

		/// <summary>
		/// Creates the pass with default settings.
		/// </summary>
		public FootPlantPass()
		{
			Config = new FootPlantPassConfig();
		}

		/// <inheritdoc/>
		public string Name
		{
			get => "Foot Plant";
		}

		/// <inheritdoc/>
		public bool Enabled { get; set; } = true;

		/// <inheritdoc/>
		public int Order
		{
			get => 60;
		}

		/// <summary>
		/// Pass settings (see <see cref="FootPlantPassConfig"/>).
		/// </summary>
		public FootPlantPassConfig Config { get; }

		/// <inheritdoc/>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="ctx"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// Feet are configured but the context carries no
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

			FootPlantPassConfig config = Config;

			if (config.Feet == null || config.Feet.Length == 0)
			{
				return;
			}

			// Contact detection consumes the source track; without a track
			// run the pass is a no-op.
			if (ctx.Track == null)
			{
				return;
			}

			if (ctx.SolverFactory == null)
			{
				throw new InvalidOperationException(
					"FootPlantPass requires an IKSolverFactory on the " +
					"PassContext (the config declares leg chains).");
			}

			if (!ReferenceEquals(_preparedFor, retarget)
				|| !ReferenceEquals(_cachedConfig, config)
				|| !ReferenceEquals(_cachedTrack, ctx.Track))
			{
				BuildCache(ctx, retarget, config);
			}

			if (_feet.Length == 0)
			{
				return;
			}

			if (ctx.FrameIndex == 0)
			{
				// A new track run: reset per-foot run state (running skate
				// mean, last full-pin position).
				for (int i = 0; i < _feet.Length; i++)
				{
					_feet[i].HasLastFullPinPosition = false;

					_feet[i].SkateRunningMean = 0f;

					_feet[i].SkateSampleCount = 0;
				}
			}

			SkeletonModel target = retarget.Target;

			PoseState targetPose = retarget.TargetPose;

			Vector3[] targetWorldPositions = retarget.TargetWorldPositions;
			Quaternion[] targetWorldRotations = retarget.TargetWorldRotations;

			for (int i = 0; i < _feet.Length; i++)
			{
				ApplyFoot(
					ctx,
					config,
					target,
					targetPose,
					targetWorldPositions,
					targetWorldRotations,
					ref _feet[i]);
			}
		}

		private void ApplyFoot(
			PassContext ctx,
			FootPlantPassConfig config,
			SkeletonModel target,
			PoseState targetPose,
			Vector3[] targetWorldPositions,
			Quaternion[] targetWorldRotations,
			ref FootCache foot)
		{
			float time = ctx.FrameTime;

			PlantInterval? interval = null;

			for (int i = 0; i < foot.Intervals.Length; i++)
			{
				if (time >= foot.Intervals[i].StartTime
					&& time <= foot.Intervals[i].EndTime)
				{
					interval = foot.Intervals[i];

					break;
				}
			}

			if (!interval.HasValue)
			{
				// No plant interval covers this frame: the FK result is
				// untouched.
				foot.HasLastFullPinPosition = false;

				return;
			}

			float envelope = PlantEnvelope(
				time,
				interval.Value.StartTime,
				interval.Value.EndTime,
				config.PlantBlend);

			if (envelope <= 0f)
			{
				foot.HasLastFullPinPosition = false;

				return;
			}

			int footIndex = foot.FootIndex;

			Vector3 fkPosition = targetWorldPositions[footIndex];

			Vector3 blendedGoal = Vector3.Lerp(
				fkPosition,
				interval.Value.PinPosition,
				envelope);

			IKGoal goal = foot.Pole.HasValue
				? IKGoal.PositionAndPole(blendedGoal, foot.Pole.Value)
				: IKGoal.PositionOnly(blendedGoal);

			int jointCount = foot.JointCount;

			Quaternion[] localRotations = ctx.GetQuaternionScratch(jointCount);

			for (int k = 0; k < jointCount; k++)
			{
				localRotations[k] = Quaternion.Normalize(
					targetPose.Local[foot.BoneIndices[k]].LocalRotation);
			}

			var state = new IKChainState
			{
				RootPosition = targetWorldPositions[foot.BoneIndices[0]],
				RootRotation = foot.RootParentIndex >= 0
					? targetWorldRotations[foot.RootParentIndex]
					: Quaternion.Identity,
				RestLocalRotations = foot.RestLocals,
				LocalRotations = localRotations,
				Lengths = foot.Lengths,
				Constraints = GetFreeConstraints(jointCount),
				BoneDirectionsLocal = foot.BoneDirectionsLocal
			};

			bool solved = foot.Solver.Solve(
				ref state,
				in goal,
				IKSolveSettings.Default);

			for (int k = 0; k < jointCount; k++)
			{
				BonePose pose = targetPose.Local[foot.BoneIndices[k]];

				pose.LocalRotation = Quaternion.Normalize(localRotations[k]);

				targetPose.SetLocal(foot.BoneIndices[k], pose);
			}

			LocatorCorrectionPass.RefreshChainWorlds(
				target,
				targetPose,
				foot.BoneIndices,
				targetWorldPositions,
				targetWorldRotations);

			// Skate: frame-to-frame horizontal drift of the foot across
			// full-pin frames (blend edges and post-interval frames break
			// the chain).
			if (envelope >= 1f)
			{
				Vector3 current = targetWorldPositions[footIndex];

				if (foot.HasLastFullPinPosition)
				{
					Vector3 horizontal = current - foot.LastFullPinPosition;

					horizontal.Y = 0f;

					float sample = horizontal.Length();

					foot.SkateSampleCount++;

					foot.SkateRunningMean = foot.SkateRunningMean
						+ (sample - foot.SkateRunningMean)
						/ foot.SkateSampleCount;
				}

				foot.LastFullPinPosition = current;

				foot.HasLastFullPinPosition = true;
			}
			else
			{
				foot.HasLastFullPinPosition = false;
			}

			ctx.Metrics.Append(
				Name,
				"foot." + foot.Label + ".Skate",
				foot.SkateRunningMean);

			ctx.Metrics.Append(
				Name,
				"foot." + foot.Label + ".Envelope",
				envelope);

			ctx.Metrics.Append(
				Name,
				"foot." + foot.Label + ".Solved",
				solved ? 1f : 0f);
		}

		// Resolves every foot (target chain, source foot, intervals, leg
		// ratio) once per retarget context + config + track; failed feet
		// are skipped with a metric, never an exception.
		private void BuildCache(
			PassContext ctx,
			RetargetContext retarget,
			FootPlantPassConfig config)
		{
			var feet = new System.Collections.Generic.List<FootCache>(
				config.Feet.Length);

			for (int i = 0; i < config.Feet.Length; i++)
			{
				if (TryResolveFoot(
					ctx,
					retarget,
					config,
					config.Feet[i],
					i,
					out FootCache foot))
				{
					feet.Add(foot);
				}
			}

			_feet = feet.ToArray();

			_preparedFor = retarget;

			_cachedConfig = config;

			_cachedTrack = ctx.Track;
		}

		private bool TryResolveFoot(
			PassContext ctx,
			RetargetContext retarget,
			FootPlantPassConfig config,
			FootPlantConfig footConfig,
			int footOrdinal,
			out FootCache cache)
		{
			cache = default;

			string label = footConfig != null && footConfig.FootId != null
				? footConfig.FootId
				: "foot" + footOrdinal;

			if (footConfig == null
				|| footConfig.ChainBoneIds == null
				|| footConfig.ChainBoneIds.Length < 2
				|| footConfig.SourceFootBoneId == null)
			{
				ctx.Metrics.Append(
					Name,
					label + ".Skipped",
					"incomplete foot configuration");

				return false;
			}

			SkeletonModel source = retarget.Source;
			SkeletonModel target = retarget.Target;

			BoneDefinition[] targetBones = target.Bones;

			int boneCount = footConfig.ChainBoneIds.Length;

			var indices = new int[boneCount];

			for (int i = 0; i < boneCount; i++)
			{
				indices[i] = target.IndexOf(footConfig.ChainBoneIds[i]);

				if (indices[i] < 0)
				{
					ctx.Metrics.Append(
						Name,
						label + ".Skipped",
						"unresolved target bone '"
						+ footConfig.ChainBoneIds[i] + "'");

					return false;
				}

				if (i > 0
					&& targetBones[indices[i]].ParentIndex != indices[i - 1])
				{
					ctx.Metrics.Append(
						Name,
						label + ".Skipped",
						"target chain is not a contiguous parent-child run");

					return false;
				}
			}

			int sourceFootIndex = source.IndexOf(footConfig.SourceFootBoneId);

			if (sourceFootIndex < 0)
			{
				ctx.Metrics.Append(
					Name,
					label + ".Skipped",
					"unresolved source foot bone '"
					+ footConfig.SourceFootBoneId + "'");

				return false;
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

			// Leg-length ratio for stride scaling: the target chain's bone
			// lengths (the lengths array just built) over the same sum on
			// the source side — the source chain is the same number of
			// links walked up from the source foot; if the walk runs out
			// of ancestors, the ratio falls back to 1.
			float targetLegLength = 0f;

			for (int k = 0; k < jointCount; k++)
			{
				targetLegLength += lengths[k];
			}

			float sourceLegLength = 0f;

			int linkCount = boneCount - 1;

			int ancestor = sourceFootIndex;

			bool sourceChainComplete = true;

			for (int k = 0; k < linkCount; k++)
			{
				int parent = source.Bones[ancestor].ParentIndex;

				if (parent < 0)
				{
					sourceChainComplete = false;

					break;
				}

				sourceLegLength += Vector3.Distance(
					source.RestWorldPositions[ancestor],
					source.RestWorldPositions[parent]);

				ancestor = parent;
			}

			float legRatio = 1f;

			if (!sourceChainComplete
				|| sourceLegLength <= NumericsHelpers.EPSILON)
			{
				ctx.Metrics.Append(
					Name,
					label + ".Note",
					"source leg chain incomplete or degenerate; "
					+ "stride ratio 1");
			}
			else
			{
				legRatio = targetLegLength / sourceLegLength;
			}

			// Source foot world positions per frame (private scratch pose
			// over the source skeleton — the pipeline's source pose must
			// not be clobbered mid-run).
			Animation.SampledTrack track = ctx.Track;

			BonePose[][] frames = track.Frames;

			PoseState scratch = GetScratchPose(source);

			var footWorlds = new Vector3[frames.Length];

			var rootWorlds = new Vector3[frames.Length];

			for (int f = 0; f < frames.Length; f++)
			{
				BonePose[] frame = frames[f];

				if (frame == null || frame.Length != source.BoneCount)
				{
					throw new ArgumentException(
						$"Frame {f} has "
						+ $"{(frame == null ? 0 : frame.Length)} bones, "
						+ $"expected {source.BoneCount} (source skeleton).");
				}

				for (int bone = 0; bone < frame.Length; bone++)
				{
					scratch.SetLocal(bone, frame[bone]);
				}

				scratch.EvaluateWorld();

				footWorlds[f] = scratch.WorldPositions[sourceFootIndex];

				rootWorlds[f] = scratch.WorldPositions[
					source.IndexOf(source.RootBoneId)];
			}

			// Contact detection: height AND horizontal speed thresholds
			// (backward frame difference; frame 0's speed is 0).
			int frameCount = frames.Length;

			var contact = new bool[frameCount];

			for (int f = 0; f < frameCount; f++)
			{
				bool low = footWorlds[f].Y - config.GroundHeight
					< config.ContactHeightThreshold;

				float speed = 0f;

				if (f > 0)
				{
					Vector3 step = footWorlds[f] - footWorlds[f - 1];

					step.Y = 0f;

					speed = step.Length() * track.FrameRate;
				}

				contact[f] = low && speed < config.ContactVelocityThreshold;
			}

			// Maximal contact runs → plant intervals with precomputed pins
			// (pin = contact-start foot world, XZ scaled about the source
			// root's XZ by the leg ratio when ScaleStride).
			var intervals =
				new System.Collections.Generic.List<PlantInterval>();

			int run = 0;

			while (run < frameCount)
			{
				if (!contact[run])
				{
					run++;

					continue;
				}

				int start = run;

				while (run < frameCount && contact[run])
				{
					run++;
				}

				int end = run - 1;

				Vector3 pin = footWorlds[start];

				if (config.ScaleStride)
				{
					Vector3 pivot = rootWorlds[start];

					pin = new Vector3(
						pivot.X + (pin.X - pivot.X) * legRatio,
						pin.Y,
						pivot.Z + (pin.Z - pivot.Z) * legRatio);
				}

				intervals.Add(new PlantInterval
				{
					StartTime = start / track.FrameRate,
					EndTime = end / track.FrameRate,
					PinPosition = pin
				});
			}

			cache = new FootCache
			{
				Valid = true,
				Label = label,
				SourceFootIndex = sourceFootIndex,
				BoneIndices = indices,
				JointCount = jointCount,
				FootIndex = indices[boneCount - 1],
				RootParentIndex = targetBones[indices[0]].ParentIndex,
				RestLocals = restLocals,
				Lengths = lengths,
				BoneDirectionsLocal = directions,
				Solver = CreateSolver(
					ctx.SolverFactory,
					footConfig.Solver,
					jointCount),
				Pole = footConfig.PolePosition,
				Intervals = intervals.ToArray()
			};

			return true;
		}

		private PoseState GetScratchPose(SkeletonModel skeleton)
		{
			if (_scratchSourcePose == null
				|| !ReferenceEquals(_scratchSourcePoseSkeleton, skeleton))
			{
				_scratchSourcePose = new PoseState(skeleton);

				_scratchSourcePose.CaptureRestFrom(skeleton);

				_scratchSourcePoseSkeleton = skeleton;
			}

			return _scratchSourcePose;
		}

		/// <summary>
		/// The pin envelope within one contact interval: smoothstep ramps
		/// 0→1 over [start, start+blend] and 1→0 over [end−blend, end]; the
		/// full pin holds between them (the envelope is the min of the two
		/// ramps, so intervals shorter than 2·blend never reach 1). A
		/// non-positive blend is a hard cut.
		/// </summary>
		internal static float PlantEnvelope(
			float time,
			float start,
			float end,
			float blend)
		{
			if (time < start || time > end)
			{
				return 0f;
			}

			if (blend <= 0f)
			{
				return 1f;
			}

			float rampIn = LocatorCorrectionPass.Smoothstep(
				(time - start) / blend);

			float rampOut = LocatorCorrectionPass.Smoothstep(
				(end - time) / blend);

			return MathF.Min(rampIn, rampOut);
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

		private static IKJointConstraint[] GetFreeConstraints(int jointCount)
		{
			var constraints = new IKJointConstraint[jointCount];

			for (int i = 0; i < jointCount; i++)
			{
				constraints[i] = IKJointConstraint.Free;
			}

			return constraints;
		}
	}
}
