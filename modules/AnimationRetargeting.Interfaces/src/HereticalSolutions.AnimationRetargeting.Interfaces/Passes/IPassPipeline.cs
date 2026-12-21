using System.Collections.Generic;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// The retargeting pass pipeline surface registered in DI
	/// (architecture doc §7): ordered passes, per-frame and full-track
	/// execution.
	/// </summary>
	/// <remarks>
	/// The pipeline is created over a host-supplied <see cref="PassContext"/>
	/// (the host owns the skeletons, poses and solver wiring), so the DI
	/// registration is a factory — each resolution builds a fresh pipeline
	/// around a fresh context. Scene-driven hosts that need a pipeline over
	/// an already-existing context construct <c>PassPipeline</c>
	/// directly instead.
	/// </remarks>
	public interface IPassPipeline
	{
		/// <summary>The context every pass runs against.</summary>
		PassContext Context { get; }

		/// <summary>
		/// The passes of this pipeline, sorted ascending by
		/// <see cref="IPass.Order"/>.
		/// </summary>
		IReadOnlyList<IPass> Passes { get; }

		/// <summary>
		/// Adds a pass, inserting it at its sorted position (ascending
		/// <see cref="IPass.Order"/>, stable among equal orders).
		/// </summary>
		void Add(IPass pass);

		/// <summary>
		/// Removes a pass. No-op when the pass is not in the pipeline.
		/// </summary>
		void Remove(IPass pass);

		/// <summary>
		/// Runs every enabled pass, in order, against the frame currently
		/// held by the context.
		/// </summary>
		void ApplyFrame();

		/// <summary>
		/// Runs the whole pipeline over every frame of the given source
		/// track.
		/// </summary>
		void ApplyTrack(Animation.SampledTrack track);
	}
}
