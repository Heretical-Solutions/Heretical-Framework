using System;
using System.Collections.Generic;

using HereticalSolutions.AnimationRetargeting.Animation;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// The pass pipeline (architecture doc §7): an ordered set of
	/// <see cref="IPass"/> instances executed per frame over a shared
	/// <see cref="PassContext"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Passes are sorted ascending by <see cref="IPass.Order"/> at
	/// <see cref="Add"/>-time (stable: equal orders keep insertion order).
	/// Per-frame execution runs enabled passes in that order; disabled
	/// passes are skipped.
	/// </para>
	/// <para>
	/// Full-track execution (<see cref="ApplyTrack"/>) loops the source
	/// track's frames: each frame's locals are pushed into
	/// <see cref="Retargeting.RetargetContext.SourcePose"/>, the frame
	/// coordinates are published on the context, and
	/// <see cref="ApplyFrame"/> runs. Curve-building passes
	/// (<see cref="CurveBuildPass"/>) finalize their product when the
	/// loop completes.
	/// </para>
	/// <para>
	/// The pipeline is stateless across runs apart from the pass list
	/// itself (passes own their run state, the context owns the scratch).
	/// Not thread-safe across a shared context — one context per
	/// concurrent bake, mirroring <see cref="Retargeting.PoseRetargeter"/>.
	/// </para>
	/// </remarks>
	public sealed class PassPipeline : IPassPipeline
	{
		private readonly List<IPass> _passes = new List<IPass>();

		private readonly PassContext _context;

		/// <summary>
		/// Creates a pipeline over the given context.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="context"/> is <c>null</c>.
		/// </exception>
		public PassPipeline(PassContext context)
		{
			_context = context ?? throw new ArgumentNullException(nameof(context));
		}

		/// <summary>The context every pass runs against.</summary>
		public PassContext Context
		{
			get => _context;
		}

		/// <summary>
		/// The passes of this pipeline, sorted ascending by
		/// <see cref="IPass.Order"/>.
		/// </summary>
		public IReadOnlyList<IPass> Passes
		{
			get => _passes;
		}

		/// <summary>
		/// Adds a pass, inserting it at its sorted position (ascending
		/// <see cref="IPass.Order"/>, stable among equal orders).
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="pass"/> is <c>null</c>.
		/// </exception>
		public void Add(IPass pass)
		{
			if (pass == null)
			{
				throw new ArgumentNullException(nameof(pass));
			}

			int index = _passes.Count;

			while (index > 0 && _passes[index - 1].Order > pass.Order)
			{
				index--;
			}

			_passes.Insert(index, pass);
		}

		/// <summary>
		/// Removes a pass. No-op when the pass is not in the pipeline.
		/// </summary>
		public void Remove(IPass pass)
		{
			_passes.Remove(pass);
		}

		/// <summary>
		/// Runs every enabled pass, in order, against the frame currently
		/// held by the context (source locals already pushed,
		/// <see cref="PassContext.FrameIndex"/> /
		/// <see cref="PassContext.FrameTime"/> already set).
		/// </summary>
		public void ApplyFrame()
		{
			Retargeting.RetargetContext retarget = _context.Retarget;

			if (!retarget.IsPrepared)
			{
				retarget.Prepare();
			}

			for (int i = 0; i < _passes.Count; i++)
			{
				IPass pass = _passes[i];

				if (!pass.Enabled)
				{
					continue;
				}

				pass.Apply(_context);
			}
		}

		/// <summary>
		/// Runs the whole pipeline over every frame of
		/// <paramref name="track"/>: per frame the source locals are pushed
		/// into the source pose, the frame coordinates are published, and
		/// <see cref="ApplyFrame"/> executes. After the last frame,
		/// <see cref="CurveBuildPass"/> (when present) finalizes its
		/// <see cref="CurveBuildPass.Result"/>.
		/// </summary>
		/// <remarks>
		/// Frame rows must match the source skeleton's bone count (as
		/// produced by <see cref="SampledTrack.Record"/>); the check mirrors
		/// <see cref="Retargeting.PoseRetargeter.RetargetTrack"/>.
		/// </remarks>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="track"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// A frame row of <paramref name="track"/> does not match the
		/// source skeleton's bone count.
		/// </exception>
		public void ApplyTrack(SampledTrack track)
		{
			if (track == null)
			{
				throw new ArgumentNullException(nameof(track));
			}

			Retargeting.RetargetContext retarget = _context.Retarget;

			if (!retarget.IsPrepared)
			{
				retarget.Prepare();
			}

			_context.Track = track;

			Skeleton.BonePose[][] frames = track.Frames;

			int sourceBoneCount = retarget.Source.BoneCount;

			for (int f = 0; f < frames.Length; f++)
			{
				Skeleton.BonePose[] sourceFrame = frames[f];

				if (sourceFrame == null || sourceFrame.Length != sourceBoneCount)
				{
					throw new ArgumentException(
						$"Frame {f} has " +
						$"{(sourceFrame == null ? 0 : sourceFrame.Length)} " +
						$"bones, expected {sourceBoneCount} (source skeleton).",
						nameof(track));
				}

				for (int bone = 0; bone < sourceBoneCount; bone++)
				{
					retarget.SourcePose.SetLocal(bone, sourceFrame[bone]);
				}

				_context.FrameIndex = f;

				_context.FrameTime = MathF.Min(
					f / track.FrameRate,
					track.Duration);

				ApplyFrame();
			}

			for (int i = 0; i < _passes.Count; i++)
			{
				if (_passes[i] is CurveBuildPass curveBuild
					&& curveBuild.Enabled)
				{
					curveBuild.FinalizeTrack();
				}
			}

			_context.Track = null;
		}
	}
}
