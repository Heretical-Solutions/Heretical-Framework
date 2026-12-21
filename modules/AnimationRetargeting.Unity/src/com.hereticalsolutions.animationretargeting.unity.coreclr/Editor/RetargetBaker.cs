using System;

using HereticalSolutions.Animation.Clips;

using HereticalSolutions.Animation.Unity.EditorTools;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using UnityEngine;

namespace HereticalSolutions.AnimationRetargeting.Unity.EditorTools
{
	/// <summary>
	/// Headless bake entry point (architecture doc §9.4): drives the full
	/// retargeting pipeline — build both skeleton models from the
	/// components, record the source clip into a <see cref="SampledTrack"/>
	/// through the supplied sampler, run the pass pipeline per frame, and
	/// return the produced <see cref="AnimationClipData"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The pipeline composition: when <c>passes</c> is <c>null</c> or
	/// empty, the default pipeline is <see cref="FkTransferPass"/> (the
	/// FK transfer, which internally reuses
	/// <see cref="PoseRetargeter"/>) followed by a terminal
	/// <see cref="CurveBuildPass"/>. When the caller supplies passes, they
	/// are used as given (a <see cref="CurveBuildPass"/> is appended when
	/// none is present — the pipeline's product is its clip). Passes are
	/// order-sorted by the pipeline itself.
	/// </para>
	/// <para>
	/// The pass context is created without an IK solver factory: passes
	/// that need IK (chain fills, locator corrections, …) throw when run
	/// without one. Interactive hosts that need IK passes compose the
	/// pipeline themselves with a solver factory from the IK.DI package.
	/// </para>
	/// <para>
	/// <b>No asset is written here.</b> Persisting the baked clip as a
	/// Unity asset is the workbench window's job; the explicit opt-in for
	/// headless/CI bakes is <see cref="BakeToAsset"/>, which forwards to
	/// the Animation family's <see cref="AnimationClipAssetWriter"/>.
	/// </para>
	/// <para>
	/// The sampler's lifecycle stays with the caller — it is NOT disposed
	/// here. Scene state is never left dirty: sampling happens through
	/// <see cref="TrackSamplerAdapter"/> (no-residual guarantees), and the
	/// target hierarchy is not touched at all (the bake is pure data:
	/// models, track, pipeline, clip).
	/// </para>
	/// </remarks>
	public static class RetargetBaker
	{
		/// <summary>
		/// Runs the full headless bake and returns the retargeted clip data.
		/// </summary>
		/// <param name="source">The source rig component.</param>
		/// <param name="sourceSampler">
		/// Sampler for the source clip (e.g. a <see cref="TrackSamplerAdapter"/>
		/// around the source's track component). Not disposed here.
		/// </param>
		/// <param name="target">The target rig component.</param>
		/// <param name="profile">
		/// The source→target mapping profile (e.g. produced by
		/// <c>BoneMapper.AutoMap</c>).
		/// </param>
		/// <param name="settings">
		/// Run options; <c>null</c> uses defaults.
		/// </param>
		/// <param name="passes">
		/// The pass set, or <c>null</c>/empty for the default
		/// <see cref="FkTransferPass"/>-only pipeline. A terminal
		/// <see cref="CurveBuildPass"/> is appended when absent.
		/// </param>
		/// <param name="frameRate">Recording frame rate (frames/second).</param>
		/// <param name="clipName">Name for the produced clip.</param>
		/// <returns>The retargeted clip.</returns>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="source"/>, <paramref name="sourceSampler"/>,
		/// <paramref name="target"/>, or <paramref name="profile"/> is
		/// <c>null</c>.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// <paramref name="frameRate"/> is not positive.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The pipeline produced no clip (a caller-supplied
		/// <see cref="CurveBuildPass"/> was disabled).
		/// </exception>
		public static AnimationClipData Bake(
			RetargetSkeletonComponent source,
			IAnimationSampler sourceSampler,
			RetargetSkeletonComponent target,
			BoneMappingProfile profile,
			RetargetSettings settings,
			IPass[] passes,
			float frameRate,
			string clipName = null)
		{
			if (source == null)
			{
				throw new ArgumentNullException(nameof(source));
			}

			if (sourceSampler == null)
			{
				throw new ArgumentNullException(nameof(sourceSampler));
			}

			if (target == null)
			{
				throw new ArgumentNullException(nameof(target));
			}

			if (profile == null)
			{
				throw new ArgumentNullException(nameof(profile));
			}

			if (!(frameRate > 0f))
			{
				throw new ArgumentException(
					$"Frame rate must be positive, got {frameRate}.",
					nameof(frameRate));
			}

			SkeletonModel sourceModel = source.BuildModel();

			SkeletonModel targetModel = target.BuildModel();

			SampledTrack track = SampledTrack.Record(
				sourceSampler,
				sourceModel,
				frameRate);

			var sourcePose = new PoseState(sourceModel);

			sourcePose.CaptureRestFrom(sourceModel);

			var targetPose = new PoseState(targetModel);

			targetPose.CaptureRestFrom(targetModel);

			var retargetContext = new RetargetContext
			{
				Source = sourceModel,
				SourcePose = sourcePose,
				Target = targetModel,
				TargetPose = targetPose,
				Mapping = profile,
				Settings = settings ?? new RetargetSettings()
			};

			// No IK solver factory: passes that need IK throw without one
			// (see the class remarks).
			var passContext = new PassContext(retargetContext, null);

			var pipeline = new PassPipeline(passContext);

			CurveBuildPass curveBuild = null;

			if (passes != null && passes.Length > 0)
			{
				foreach (IPass pass in passes)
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

			if (clipName != null)
			{
				result.Name = clipName;
			}

			return result;
		}

		/// <summary>
		/// <see cref="Bake"/> plus persisting the result as a Unity
		/// <see cref="AnimationClip"/> asset via
		/// <see cref="AnimationClipAssetWriter"/> — the explicit opt-in for
		/// headless/CI bakes. Interactive asset creation normally belongs
		/// to the workbench window layer.
		/// </summary>
		/// <param name="assetPath">
		/// Asset path ("Assets/...") to persist the clip at.
		/// </param>
		/// <param name="rotationMode">Rotation export mode.</param>
		/// <returns>The persisted clip.</returns>
		public static AnimationClip BakeToAsset(
			RetargetSkeletonComponent source,
			IAnimationSampler sourceSampler,
			RetargetSkeletonComponent target,
			BoneMappingProfile profile,
			RetargetSettings settings,
			IPass[] passes,
			float frameRate,
			string assetPath,
			string clipName = null,
			RotationExportMode rotationMode = RotationExportMode.EulerUnrolled)
		{
			if (string.IsNullOrEmpty(assetPath))
			{
				throw new ArgumentException(
					"Asset path must be a non-empty \"Assets/...\" path.",
					nameof(assetPath));
			}

			AnimationClipData data = Bake(
				source,
				sourceSampler,
				target,
				profile,
				settings,
				passes,
				frameRate,
				clipName);

			return AnimationClipAssetWriter.Write(data, assetPath, rotationMode);
		}
	}
}
