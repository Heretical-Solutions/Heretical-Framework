using System;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Order-90 pass (terminal): samples the solved target pose into a
	/// frame buffer every frame, and on
	/// <see cref="PassPipeline.ApplyTrack"/> completion produces the
	/// <see cref="AnimationClipData"/> (<see cref="Result"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Per frame the pass deep-copies the target pose locals into its
	/// frame buffer — it is deliberately the LAST pass (order 90), so the
	/// recorded pose is the fully processed one (FK transfer, chain fills,
	/// twist distribution, and any other enabled passes have all run).
	/// </para>
	/// <para>
	/// On track completion the buffered frames are assembled into a
	/// <see cref="SampledTrack"/> and converted through
	/// <see cref="SampledTrackConverter.ToClipData"/> — reused as-is, so
	/// the converter owns the channel layout (three channels per bone,
	/// keyed by bone id), key timing, and quaternion neighborhood
	/// continuity, exactly like the
	/// <see cref="Retargeting.PoseRetargeter.RetargetTrack"/> bake. Key
	/// times stay on the source track's frame grid;
	/// <see cref="CurveBuildPassConfig.FrameRateOverride"/> is carried as
	/// the clip's nominal rate metadata only.
	/// </para>
	/// <para>
	/// Key reduction (off by default): when
	/// <see cref="CurveBuildPassConfig.ReductionTolerance"/> is positive,
	/// every channel is reduced via <c>CurveOps.Reduce</c> (radians for
	/// rotation channels, world units for position/scale channels).
	/// Channels whose target id is listed in
	/// <see cref="CurveBuildPassConfig.IkCriticalTargetIds"/> reduce with
	/// <see cref="CurveBuildPassConfig.IkCriticalReductionTolerance"/>
	/// instead — the IK-split tolerance concept of §7 (channels an IK
	/// landing feeds get their own, typically tighter, budget).
	/// </para>
	/// <para>
	/// Interactive use (no track run): with <see cref="PassContext.Track"/>
	/// unset the pass records each <see cref="Apply"/> into the buffer and
	/// does not finalize; calling <see cref="FinalizeTrack"/> manually
	/// builds the clip from whatever was recorded. A new recording starts
	/// implicitly when frame 0 is recorded.
	/// </para>
	/// <para>
	/// The frame buffer is reused across track runs (grown when the track
	/// needs more frames); <see cref="Result"/> is replaced on every
	/// finalization.
	/// </para>
	/// </remarks>
	public sealed class CurveBuildPass : IPass
	{
		private BonePose[][] _frames = new BonePose[0][];

		private int _frameCount;

		private PassContext _lastContext;

		/// <summary>
		/// Creates the pass with default settings.
		/// </summary>
		public CurveBuildPass()
		{
			Config = new CurveBuildPassConfig();
		}

		/// <inheritdoc/>
		public string Name
		{
			get => "Curve Build";
		}

		/// <inheritdoc/>
		public bool Enabled { get; set; } = true;

		/// <inheritdoc/>
		public int Order
		{
			get => 90;
		}

		/// <summary>
		/// Pass settings (see <see cref="CurveBuildPassConfig"/>).
		/// </summary>
		public CurveBuildPassConfig Config { get; }

		/// <summary>
		/// The clip produced by the last <see cref="FinalizeTrack"/> call;
		/// <c>null</c> until the first finalization.
		/// </summary>
		public AnimationClipData Result { get; private set; }

		/// <summary>
		/// Number of frames recorded into the frame buffer since recording
		/// (re)started at frame 0.
		/// </summary>
		public int RecordedFrameCount
		{
			get => _frameCount;
		}

		/// <summary>
		/// Records the current target pose locals into the frame buffer.
		/// </summary>
		/// <remarks>
		/// The pass remembers the context of the most recent frame; the
		/// pipeline finalization (<see cref="PassPipeline.ApplyTrack"/>)
		/// and manual <see cref="FinalizeTrack"/> calls operate on it.
		/// </remarks>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="ctx"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The context carries a negative frame index.
		/// </exception>
		public void Apply(PassContext ctx)
		{
			if (ctx == null)
			{
				throw new ArgumentNullException(nameof(ctx));
			}

			int frameIndex = ctx.FrameIndex;

			if (frameIndex < 0)
			{
				throw new InvalidOperationException(
					"CurveBuildPass requires a non-negative frame index " +
					"on the pass context.");
			}

			BonePose[] locals = ctx.Retarget.TargetPose.Local;

			if (frameIndex == 0)
			{
				// A new run starts at frame 0; stale frames of a previous,
				// longer track are discarded.
				_frameCount = 0;
			}

			EnsureFrameCapacity(frameIndex + 1);

			var frame = new BonePose[locals.Length];

			Array.Copy(locals, frame, locals.Length);

			_frames[frameIndex] = frame;

			_frameCount = frameIndex + 1;

			_lastContext = ctx;
		}

		/// <summary>
		/// Explicitly starts a new recording (drops the buffered frames).
		/// Recording restarts implicitly when frame 0 is applied; this
		/// method exists for hosts that record frame indices that do not
		/// start at 0.
		/// </summary>
		public void BeginTrack()
		{
			_frameCount = 0;
		}

		/// <summary>
		/// Builds the <see cref="AnimationClipData"/> from the recorded
		/// frames and stores it in <see cref="Result"/>. Operates on the
		/// context of the most recently recorded frame.
		/// </summary>
		/// <param name="clipName">
		/// Name for the produced clip (<c>null</c> → empty).
		/// </param>
		/// <returns>
		/// The produced clip (same instance as <see cref="Result"/>).
		/// </returns>
		/// <exception cref="InvalidOperationException">
		/// No frames were recorded, or the context carries no track.
		/// </exception>
		public AnimationClipData FinalizeTrack(string clipName = null)
		{
			if (_frameCount == 0 || _lastContext == null)
			{
				throw new InvalidOperationException(
					"CurveBuildPass has no recorded frames to finalize.");
			}

			PassContext ctx = _lastContext;

			SampledTrack track = ctx.Track;

			if (track == null)
			{
				throw new InvalidOperationException(
					"CurveBuildPass requires the source track on the pass " +
					"context to finalize (run it via " +
					"PassPipeline.ApplyTrack or set PassContext.Track " +
					"before calling FinalizeTrack).");
			}

			var recorded = new BonePose[_frameCount][];

			Array.Copy(_frames, recorded, _frameCount);

			float frameRate = Config.FrameRateOverride ?? track.FrameRate;

			var solvedTrack = new SampledTrack
			{
				FrameRate = frameRate,
				Duration = track.Duration,
				Frames = recorded
			};

			AnimationClipData clip = SampledTrackConverter.ToClipData(
				solvedTrack,
				ctx.Retarget.Target,
				clipName);

			clip.FrameRate = frameRate;

			ApplyReduction(ctx, clip);

			Result = clip;

			return clip;
		}

		// Reduction pass over the produced clip: per channel, CurveOps.
		// Reduce with the channel's tolerance (the IK-split concept:
		// IK-critical target ids reduce with their own tolerance).
		private void ApplyReduction(PassContext ctx, AnimationClipData clip)
		{
			float tolerance = Config.ReductionTolerance;

			float ikTolerance = Config.IkCriticalReductionTolerance;

			if (tolerance <= 0f && ikTolerance <= 0f)
			{
				return;
			}

			string[] ikCriticalIds = Config.IkCriticalTargetIds
				?? new string[0];

			AnimationChannel[] channels = clip.Channels;

			int reducedChannels = 0;

			float removedFractionSum = 0f;

			for (int c = 0; c < channels.Length; c++)
			{
				AnimationChannel channel = channels[c];

				if (channel == null || channel.Binding.TargetId == null)
				{
					continue;
				}

				bool ikCritical = false;

				for (int i = 0; i < ikCriticalIds.Length; i++)
				{
					if (string.Equals(
						ikCriticalIds[i],
						channel.Binding.TargetId,
						StringComparison.Ordinal))
					{
						ikCritical = true;

						break;
					}
				}

				float channelTolerance = ikCritical
					? ikTolerance
					: tolerance;

				if (channelTolerance <= 0f)
				{
					continue;
				}

				float removedFraction = 0f;

				switch (channel.Binding.Property)
				{
					case EChannelProperty.LocalPosition:
					case EChannelProperty.LocalScale:

						if (channel.Vec3 != null)
						{
							removedFraction = CurveOps.Reduce(
								channel.Vec3,
								channelTolerance);
						}

						break;

					case EChannelProperty.LocalRotation:

						if (channel.Quat != null)
						{
							removedFraction = CurveOps.Reduce(
								channel.Quat,
								channelTolerance);
						}

						break;
				}

				if (removedFraction > 0f)
				{
					reducedChannels++;

					removedFractionSum += removedFraction;
				}
			}

			ctx.Metrics.Append(
				Name,
				"ReducedChannels",
				reducedChannels);

			ctx.Metrics.Append(
				Name,
				"AverageRemovedKeyFraction",
				reducedChannels > 0
					? removedFractionSum / reducedChannels
					: 0f);
		}

		private void EnsureFrameCapacity(int frameCount)
		{
			if (_frames.Length >= frameCount)
			{
				return;
			}

			int capacity = frameCount > _frames.Length * 2
				? frameCount
				: _frames.Length * 2;

			var grown = new BonePose[capacity][];

			Array.Copy(_frames, grown, _frameCount);

			_frames = grown;
		}
	}
}
