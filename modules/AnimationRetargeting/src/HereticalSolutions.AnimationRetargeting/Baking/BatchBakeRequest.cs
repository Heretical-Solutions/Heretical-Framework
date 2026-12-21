using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.IK;

namespace HereticalSolutions.AnimationRetargeting.Baking
{
	/// <summary>
	/// Input bundle for <see cref="BatchBaker"/>: N source clips (as
	/// samplers) × 1 source→target mapping → N baked clips (+ N
	/// validation reports).
	/// </summary>
	/// <remarks>
	/// The batch shares the skeleton pair, profile, settings, pass set,
	/// IK solver factory and frame rate across all clips; per-clip state
	/// (retarget/pass contexts, metrics) is created fresh for every
	/// sampler. The pass INSTANCES are reused across clips — the
	/// <see cref="IPass"/> contract forbids frame-to-frame state leaks
	/// between track runs, so a shared pass array is safe (and matches
	/// the workbench's interactive pipeline reuse).
	/// </remarks>
	public sealed class BatchBakeRequest
	{
		/// <summary>
		/// One sampler per source clip to bake. Not disposed by the
		/// baker — the lifecycle stays with the caller.
		/// </summary>
		public IAnimationSampler[] Samplers;

		/// <summary>The source skeleton model.</summary>
		public SkeletonModel SourceSkeleton;

		/// <summary>The target skeleton model.</summary>
		public SkeletonModel TargetSkeleton;

		/// <summary>The source→target mapping profile.</summary>
		public BoneMappingProfile Profile;

		/// <summary>
		/// Run options; <c>null</c> uses defaults
		/// (<see cref="RetargetSettings"/>).
		/// </summary>
		public RetargetSettings Settings;

		/// <summary>
		/// The pass set applied per clip, or <c>null</c>/empty for the
		/// default <see cref="FkTransferPass"/>-only pipeline. A terminal
		/// <see cref="CurveBuildPass"/> is appended when absent (the
		/// pipeline's product is its clip).
		/// </summary>
		public IPass[] Passes;

		/// <summary>
		/// The IK solver factory IK passes resolve solvers from. May be
		/// <c>null</c> when no enabled pass uses IK (an IK pass throws
		/// when it runs without a factory).
		/// </summary>
		public IKSolverFactory SolverFactory;

		/// <summary>Recording frame rate (frames per second).</summary>
		public float FrameRate = 30f;

		/// <summary>
		/// Optional per-clip names (index-aligned with
		/// <see cref="Samplers"/>); <c>null</c> entries keep the name the
		/// pipeline produced (empty).
		/// </summary>
		public string[] ClipNames;

		/// <summary>
		/// When <c>true</c> (default), a
		/// <see cref="RetargetValidationReport"/> is built per baked clip.
		/// </summary>
		public bool ProduceReports = true;
	}
}
