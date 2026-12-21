using System;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Retargeting;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Order-10 pass: the base FK transfer (architecture doc §6.1–6.3),
	/// wrapping <see cref="PoseRetargeter.RetargetFrame"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The pass is a thin adapter: per frame it delegates to the
	/// retargeter, which performs the rest-delta rotation transfer, the
	/// hips translation scaling, the root motion modes, and the helper
	/// follow fallback, publishing the solved world transforms into the
	/// context's target scratch arrays for downstream passes.
	/// </para>
	/// <para>
	/// Which parts run is selected by <see cref="Config"/>; the run
	/// options themselves stay on
	/// <see cref="RetargetContext.Settings"/>
	/// (<see cref="RetargetSettings.IncludeUnmappedAsRest"/>,
	/// <see cref="RetargetSettings.HelperFollowWeight"/>, tolerances), so
	/// the pipeline bake and the direct retargeter call behave identically.
	/// </para>
	/// </remarks>
	public sealed class FkTransferPass : IPass
	{
		private readonly PoseRetargeter _retargeter;

		/// <summary>
		/// Creates the pass with default settings.
		/// </summary>
		public FkTransferPass()
		{
			_retargeter = new PoseRetargeter();

			Config = new FkTransferPassConfig();
		}

		/// <inheritdoc/>
		public string Name
		{
			get => "FK Transfer";
		}

		/// <inheritdoc/>
		public bool Enabled { get; set; } = true;

		/// <inheritdoc/>
		public int Order
		{
			get => 10;
		}

		/// <summary>Pass settings (see <see cref="FkTransferPassConfig"/>).</summary>
		public FkTransferPassConfig Config { get; }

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

			if (!Config.TransferRotations && !Config.TransferHipsTranslation)
			{
				// Nothing to transfer; leave the pose (and the stale
				// scratch arrays) untouched — downstream passes treat the
				// frame as baseline.
				return;
			}

			if (Config.TransferRotations && Config.TransferHipsTranslation)
			{
				// The standard FK transfer, unchanged.
				_retargeter.RetargetFrame(retarget);

				return;
			}

			if (!Config.TransferRotations)
			{
				// Hips translation only: run the retargeter against a
				// profile view with no mapping entries, so every bone takes
				// the untouched-baseline path and only the hips translation
				// (§6.3) lands. The shared profile instance is not
				// mutated — a shallow substitute carries the same root
				// motion and scale data.
				BoneMappingProfile original = retarget.Mapping;

				var rotationsSuppressed = new BoneMappingProfile
				{
					Name = original.Name,
					SourceSkeletonFingerprint = original.SourceSkeletonFingerprint,
					TargetSkeletonFingerprint = original.TargetSkeletonFingerprint,
					Entries = new BoneMappingEntry[0],
					RootMotion = original.RootMotion,
					HipTranslationScale = original.HipTranslationScale,
					OverrideHipScale = original.OverrideHipScale,
					ChainMappings = original.ChainMappings,
					SourceAlignmentRotations = original.SourceAlignmentRotations,
					TargetAlignmentRotations = original.TargetAlignmentRotations
				};

				try
				{
					retarget.Mapping = rotationsSuppressed;

					retarget.Invalidate();

					_retargeter.RetargetFrame(retarget);
				}
				finally
				{
					retarget.Mapping = original;

					retarget.Invalidate();
				}

				return;
			}

			// Rotations only: suppress the hips write by clearing the hips
			// binding for the duration of the frame (restored afterwards;
			// HipsRestHeight is recomputed on assignment).
			string hipsBoneId = retarget.Target.HipsBoneId;

			try
			{
				retarget.Target.HipsBoneId = null;

				_retargeter.RetargetFrame(retarget);
			}
			finally
			{
				retarget.Target.HipsBoneId = hipsBoneId;
			}
		}
	}
}
