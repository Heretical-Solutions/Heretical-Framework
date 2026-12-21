namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// One ordered, individually enableable retargeting pass (architecture
	/// doc §7): the building block of the pass pipeline.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Per-frame contract: <see cref="Apply"/> is invoked once per frame
	/// with the <see cref="PassContext"/> the pipeline is processing. The
	/// source frame's locals are already pushed into
	/// <see cref="Retargeting.RetargetContext.SourcePose"/>, and
	/// <see cref="PassContext.FrameIndex"/> / <see cref="PassContext.FrameTime"/>
	/// identify the frame. A pass reads the pose the preceding passes left
	/// behind and writes its results into
	/// <see cref="Retargeting.RetargetContext.TargetPose"/> via
	/// <see cref="Skeleton.PoseState.SetLocal(int, in Skeleton.BonePose)"/>.
	/// </para>
	/// <para>
	/// World-space data downstream passes consume comes from the context's
	/// target scratch arrays
	/// (<see cref="Retargeting.RetargetContext.TargetWorldPositions"/> /
	/// <see cref="Retargeting.RetargetContext.TargetWorldRotations"/>), NOT
	/// from a fresh FK evaluation: a pass that rewrites target locals must
	/// keep those arrays coherent for the bones it touched and their
	/// descendants (see <c>ChainFillPass</c> for the reference
	/// implementation).
	/// </para>
	/// <para>
	/// Passes are sorted ascending by <see cref="Order"/> at pipeline
	/// insertion time; disabled passes are skipped. The same code path
	/// serves scrub-preview and final bake, so a pass must be
	/// deterministic for identical inputs and must not leak
	/// frame-to-frame state between two track runs.
	/// </para>
	/// </remarks>
	public interface IPass
	{
		/// <summary>Display name (metric labels, UI foldouts).</summary>
		string Name { get; }

		/// <summary>When <c>false</c>, the pipeline skips the pass.</summary>
		bool Enabled { get; set; }

		/// <summary>Sort key; the pipeline runs passes ascending.</summary>
		int Order { get; }

		/// <summary>
		/// Applies the pass to the frame held by <paramref name="ctx"/>.
		/// </summary>
		void Apply(PassContext ctx);
	}
}
