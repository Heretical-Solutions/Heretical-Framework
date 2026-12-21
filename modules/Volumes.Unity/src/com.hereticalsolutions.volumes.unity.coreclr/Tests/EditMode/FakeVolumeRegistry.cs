using System;
using System.Collections.Generic;

using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes.Unity.Tests
{
	/// <summary>
	/// Minimal <see cref="IVolumeRegistry"/> double for the adapter tests: it
	/// records the Add/Remove/Update verbs the adapter actually calls and keeps
	/// the instance set coherent. The query and tracking surface is not used by
	/// the adapter and throws, pinning that the adapter never touches it.
	/// </summary>
	public sealed class FakeVolumeRegistry : IVolumeRegistry
	{
		private readonly List<IVolumeInstance> instances = new List<IVolumeInstance>();

		private readonly HashSet<object> tracked = new HashSet<object>();

		/// <summary>Number of successful Add calls.</summary>
		public int AddCount { get; private set; }

		/// <summary>Number of successful Remove calls.</summary>
		public int RemoveCount { get; private set; }

		/// <summary>Number of successful Update calls (registered instances only).</summary>
		public int UpdateCount { get; private set; }

		/// <inheritdoc/>
		public int Count => instances.Count;

		/// <inheritdoc/>
		public int TrackedTargetCount => tracked.Count;

		/// <inheritdoc/>
		public void Add(IVolumeInstance instance)
		{
			instances.Add(instance);
			AddCount++;
		}

		/// <inheritdoc/>
		public bool Remove(IVolumeInstance instance)
		{
			bool removed = instances.Remove(instance);

			if (removed)
				RemoveCount++;

			return removed;
		}

		/// <inheritdoc/>
		public bool Update(IVolumeInstance instance)
		{
			if (!instances.Contains(instance))
				return false;

			UpdateCount++;

			return true;
		}

		/// <inheritdoc/>
		public bool Contains(IVolumeInstance instance) => instances.Contains(instance);

		/// <inheritdoc/>
		public void Clear() => instances.Clear();

		/// <inheritdoc/>
		public void TrackTarget(object target)
		{
			if (target != null)
				tracked.Add(target);
		}

		/// <inheritdoc/>
		public bool UntrackTarget(object target) => tracked.Remove(target);

		/// <inheritdoc/>
		public bool IsTracked(object target) => tracked.Contains(target);

		/// <inheritdoc/>
		public void QueryPoint<TVisitor>(Vector3 point, ref TVisitor visitor)
			where TVisitor : IVolumeQueryVisitor
			=> throw new NotSupportedException(
				"The Volumes.Unity adapter does not query the registry.");

		/// <inheritdoc/>
		public void QueryAABB<TVisitor>(in AABB3 bounds, ref TVisitor visitor)
			where TVisitor : IVolumeQueryVisitor
			=> throw new NotSupportedException(
				"The Volumes.Unity adapter does not query the registry.");

		/// <inheritdoc/>
		public void UpdateTracking<TTarget>(
			IReadOnlyList<VolumeTargetSample<TTarget>> targets,
			IVolumeTrackingListener<TTarget> listener)
			=> throw new NotSupportedException(
				"The Volumes.Unity adapter does not drive tracking.");
	}
}