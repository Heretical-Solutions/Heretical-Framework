using System;

using HereticalSolutions.Animation.Clips;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Baking
{
	/// <summary>
	/// Engine-free batch bake (architecture doc §14): N source
	/// clips × 1 mapping → N baked <see cref="AnimationClipData"/>s,
	/// optionally with a <see cref="RetargetValidationReport"/> per clip.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Per clip the canonical per-track path runs, exactly as the Unity
	/// editor layer's <c>RetargetBaker.Bake</c> drives it: the sampler is
	/// recorded into a <see cref="SampledTrack"/>
	/// (<see cref="SampledTrack.Record"/>), then a
	/// <see cref="PassPipeline"/> over a fresh
	/// <see cref="RetargetContext"/>/<see cref="PassContext"/> applies the
	/// pass set per frame (<see cref="PassPipeline.ApplyTrack"/>), and
	/// the terminal <see cref="CurveBuildPass"/> produces the clip. The
	/// default pipeline (no passes supplied) is
	/// <see cref="FkTransferPass"/> + <see cref="CurveBuildPass"/>; a
	/// caller-supplied pass set is used as given, with a
	/// <see cref="CurveBuildPass"/> appended when none is present.
	/// (<see cref="Retargeting.PoseRetargeter.RetargetTrack"/> is the
	/// FK-only shortcut; the pass pipeline is the canonical full
	/// path, so the batch goes through it.)
	/// </para>
	/// <para>
	/// Asset writing is NOT here — persisting clips stays in the Unity
	/// editor layer (<c>RetargetBaker.BakeToAsset</c> / the workbench
	/// window). Samplers are not disposed (their lifecycle stays with the
	/// caller).
	/// </para>
	/// <para>
	/// Determinism: identical requests produce bit-identical clips (the
	/// pipeline is deterministic per the <see cref="IPass"/> contract and
	/// every per-clip context starts rest-seeded and fresh).
	/// </para>
	/// </remarks>
	public static class BatchBaker
	{
		/// <summary>
		/// Bakes every sampler of the request and returns the clips.
		/// </summary>
		/// <param name="request">The batch input bundle.</param>
		/// <param name="reports">
		/// Receives one <see cref="RetargetValidationReport"/> per baked
		/// clip (index-aligned with the result) when
		/// <see cref="BatchBakeRequest.ProduceReports"/> is set; an empty
		/// array otherwise.
		/// </param>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="request"/> or any of
		/// <see cref="BatchBakeRequest.Samplers"/>,
		/// <see cref="BatchBakeRequest.SourceSkeleton"/>,
		/// <see cref="BatchBakeRequest.TargetSkeleton"/>,
		/// <see cref="BatchBakeRequest.Profile"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// <see cref="BatchBakeRequest.FrameRate"/> is not positive, or a
		/// sampler is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// A clip's pipeline produced no clip (its
		/// <see cref="CurveBuildPass"/> was disabled).
		/// </exception>
		public static AnimationClipData[] BatchBake(
			BatchBakeRequest request,
			out RetargetValidationReport[] reports)
		{
			ValidateRequest(request);

			IAnimationSampler[] samplers = request.Samplers;

			int clipCount = samplers.Length;

			var clips = new AnimationClipData[clipCount];

			var builtReports = request.ProduceReports
				? new RetargetValidationReport[clipCount]
				: new RetargetValidationReport[0];

			RetargetSettings settings =
				request.Settings ?? new RetargetSettings();

			for (int i = 0; i < clipCount; i++)
			{
				IAnimationSampler sampler = samplers[i];

				if (sampler == null)
				{
					throw new ArgumentException(
						$"Sampler at index {i} is null.",
						nameof(request));
				}

				SampledTrack track = SampledTrack.Record(
					sampler,
					request.SourceSkeleton,
					request.FrameRate);

				AnimationClipData clip = BakeTrack(
					track,
					request,
					settings,
					out PassMetrics passMetrics);

				string clipName = request.ClipNames != null
					&& i < request.ClipNames.Length
						? request.ClipNames[i]
						: null;

				if (clipName != null)
				{
					clip.Name = clipName;
				}

				clips[i] = clip;

				if (request.ProduceReports)
				{
					builtReports[i] = RetargetValidationReport.Build(
						request.SourceSkeleton,
						request.TargetSkeleton,
						request.Profile,
						track,
						clip,
						passMetrics);
				}
			}

			reports = builtReports;

			return clips;
		}

		/// <summary>
		/// Bakes every sampler and returns the clips, discarding the
		/// per-clip validation reports. Convenience wrapper over
		/// <see cref="BatchBake(BatchBakeRequest, out RetargetValidationReport[])"/>
		/// for callers that only need the clips.
		/// </summary>
		/// <param name="samplers">One sampler per source clip to bake.</param>
		/// <param name="source">The source skeleton model.</param>
		/// <param name="target">The target skeleton model.</param>
		/// <param name="profile">The source→target mapping profile.</param>
		/// <param name="settings">Run options; <c>null</c> uses defaults.</param>
		/// <param name="passes">
		/// The pass set applied per clip, or <c>null</c>/empty for the
		/// default <see cref="FkTransferPass"/>-only pipeline (a terminal
		/// <see cref="CurveBuildPass"/> is appended when absent).
		/// </param>
		/// <param name="frameRate">Recording frame rate (frames per second).</param>
		/// <returns>The baked clips, index-aligned with the samplers.</returns>
		public static AnimationClipData[] BatchBake(
			IAnimationSampler[] samplers,
			SkeletonModel source,
			SkeletonModel target,
			BoneMappingProfile profile,
			RetargetSettings settings,
			IPass[] passes,
			float frameRate)
		{
			var request = new BatchBakeRequest
			{
				Samplers = samplers,
				SourceSkeleton = source,
				TargetSkeleton = target,
				Profile = profile,
				Settings = settings,
				Passes = passes,
				FrameRate = frameRate,
				ProduceReports = false,
			};

			return BatchBake(request, out _);
		}

		// The canonical per-track bake (mirrors RetargetBaker.Bake's
		// pipeline composition): fresh contexts, caller pass set (or the
		// default FK transfer), a guaranteed terminal CurveBuildPass, and
		// the pipeline's ApplyTrack driving every frame.
		private static AnimationClipData BakeTrack(
			SampledTrack track,
			BatchBakeRequest request,
			RetargetSettings settings,
			out PassMetrics passMetrics)
		{
			var sourcePose = new PoseState(request.SourceSkeleton);

			sourcePose.CaptureRestFrom(request.SourceSkeleton);

			var targetPose = new PoseState(request.TargetSkeleton);

			targetPose.CaptureRestFrom(request.TargetSkeleton);

			var retargetContext = new RetargetContext
			{
				Source = request.SourceSkeleton,
				SourcePose = sourcePose,
				Target = request.TargetSkeleton,
				TargetPose = targetPose,
				Mapping = request.Profile,
				Settings = settings,
			};

			var passContext = new PassContext(
				retargetContext,
				request.SolverFactory);

			var pipeline = new PassPipeline(passContext);

			CurveBuildPass curveBuild = null;

			if (request.Passes != null && request.Passes.Length > 0)
			{
				foreach (IPass pass in request.Passes)
				{
					if (pass == null)
					{
						continue;
					}

					pipeline.Add(pass);

					if (pass is CurveBuildPass candidate)
					{
						curveBuild = candidate;
					}
				}
			}
			else
			{
				pipeline.Add(new FkTransferPass());
			}

			if (curveBuild == null)
			{
				curveBuild = new CurveBuildPass();

				pipeline.Add(curveBuild);
			}

			// Runs every pass per frame and finalizes the curve build.
			pipeline.ApplyTrack(track);

			AnimationClipData result = curveBuild.Result;

			if (result == null)
			{
				throw new InvalidOperationException(
					"The pipeline produced no clip: its CurveBuildPass was " +
					"disabled during the track run.");
			}

			passMetrics = passContext.Metrics;

			return result;
		}

		private static void ValidateRequest(BatchBakeRequest request)
		{
			if (request == null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			if (request.Samplers == null)
			{
				throw new ArgumentNullException(
					nameof(request),
					"BatchBakeRequest.Samplers is not assigned.");
			}

			if (request.SourceSkeleton == null)
			{
				throw new ArgumentNullException(
					nameof(request),
					"BatchBakeRequest.SourceSkeleton is not assigned.");
			}

			if (request.TargetSkeleton == null)
			{
				throw new ArgumentNullException(
					nameof(request),
					"BatchBakeRequest.TargetSkeleton is not assigned.");
			}

			if (request.Profile == null)
			{
				throw new ArgumentNullException(
					nameof(request),
					"BatchBakeRequest.Profile is not assigned.");
			}

			if (!(request.FrameRate > 0f))
			{
				throw new ArgumentException(
					$"Frame rate must be positive, got {request.FrameRate}.",
					nameof(request));
			}
		}
	}
}
