using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Spatial index over placed volumes (<see cref="IVolumeInstance"/>).
	/// Broadphase is delegated to a SpacePartitioning index backend; narrow-phase
	/// filtering against actual shapes happens per candidate. Query paths use pooled
	/// buffers and visitor callbacks; first use and capacity/state growth can allocate.
	/// </summary>
	public interface IVolumeRegistry
	{
		/// <summary>Number of registered volume instances.</summary>
		int Count { get; }

		/// <summary>Number of currently tracked targets.</summary>
		int TrackedTargetCount { get; }

		/// <summary>
		/// Registers an instance. Throws if already registered. The instance is
		/// indexed by its current <see cref="IVolumeInstance.GetWorldBounds"/>.
		/// </summary>
		void Add(IVolumeInstance instance);

		/// <summary>
		/// Removes an instance. Returns false if not registered. Tracked targets
		/// that were inside the removed instance receive an exit event on the next
		/// <see cref="UpdateTracking{TTarget}"/> call.
		/// </summary>
		bool Remove(IVolumeInstance instance);

		/// <summary>
		/// Re-indexes an instance after its transform changed. Returns false if
		/// not registered. Does NOT re-evaluate tracking; call
		/// <see cref="UpdateTracking{TTarget}"/> to emit deltas.
		/// </summary>
		bool Update(IVolumeInstance instance);

		/// <summary>True if the instance is registered.</summary>
		bool Contains(IVolumeInstance instance);

		/// <summary>
		/// Removes all instances. Tracked-target membership sets are cleared
		/// without emitting events (nothing is registered anymore).
		/// </summary>
		void Clear();

		/// <summary>
		/// Visits every instance whose shape contains the point, ordered by
		/// descending <see cref="IVolumeInstance.Priority"/> (stable for ties).
		/// Results are gathered into pooled buffers and sorted before visiting;
		/// first use and capacity growth can allocate.
		/// </summary>
		/// <returns>Return false from the visitor to early-out.</returns>
		void QueryPoint<TVisitor>(Vector3 point, ref TVisitor visitor)
			where TVisitor : IVolumeQueryVisitor;

		/// <summary>
		/// Visits every instance whose shape intersects the query box
		/// (narrow-phase: <see cref="IVolume.Classify"/> is not
		/// <see cref="EVolumeClassification.Outside"/>). Unordered.
		/// Uses pooled buffers; first use and capacity growth can allocate.
		/// </summary>
		void QueryAABB<TVisitor>(in AABB3 bounds, ref TVisitor visitor)
			where TVisitor : IVolumeQueryVisitor;

		/// <summary>
		/// Begins tracking a target. On the next <see cref="UpdateTracking{TTarget}"/>
		/// call the target's full membership is established and reported as enter
		/// events. Tracking the same target twice is a no-op.
		/// </summary>
		void TrackTarget(object target);

		/// <summary>
		/// Stops tracking a target without emitting exit events for its current
		/// membership. Returns false if the target was not tracked.
		/// </summary>
		bool UntrackTarget(object target);

		/// <summary>
		/// True if the target is currently tracked.
		/// </summary>
		bool IsTracked(object target);

		/// <summary>
		/// Re-evaluates the membership of every tracked target at the given
		/// positions and emits delta events (one per instance change) to the
		/// listener: an instance the target is newly inside of produces
		/// <see cref="IVolumeTrackingListener{TTarget}.OnEnteredVolume"/>, one it is
		/// no longer inside of produces
		/// <see cref="IVolumeTrackingListener{TTarget}.OnExitedVolume"/>.
		/// Instances removed since the last update produce a final exit event.
		/// Cadence is consumer-driven; call this as often as you need deltas.
		/// Gather buffers are pooled internally; tracking-state creation/growth and
		/// listener behavior can allocate.
		/// </summary>
		void UpdateTracking<TTarget>(
			IReadOnlyList<VolumeTargetSample<TTarget>> targets,
			IVolumeTrackingListener<TTarget> listener);
	}
}
