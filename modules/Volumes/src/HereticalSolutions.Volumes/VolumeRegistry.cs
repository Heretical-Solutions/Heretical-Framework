using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Spatial index over placed volume instances, backed by a
	/// <see cref="LooseOctree3D{TValue}"/> (dynamic sets; the root auto-grows toward
	/// out-of-bounds inserts). Narrow-phase filtering is exact shape containment;
	/// broadphase is the instance's world AABB.
	///
	/// Query paths gather results into pooled buffers, sort point queries by stable
	/// descending priority, and visit through caller-supplied struct visitors.
	/// First use and buffer/tracking-state growth can allocate managed memory.
	///
	/// Enter/exit tracking keeps per-target membership state; deltas are emitted when
	/// the consumer calls <see cref="UpdateTracking{TTarget}"/> (cadence is
	/// consumer-driven). Instances removed while tracked emit a final exit event.
	///
	/// Not thread-safe. Mutating the registry from inside a query callback throws.
	/// </summary>
	public sealed class VolumeRegistry : IVolumeRegistry
	{
		private const int DefaultResultCapacity = 64;

		private readonly LooseOctree3D<IVolumeInstance> index;

		// Pooled query buffers.
		private readonly Stack<List<QueryEntry>> queryBufferPool = new Stack<List<QueryEntry>>();

		private int activeQueries;

		// Tracking state: target -> membership set.
		private sealed class TrackingState
		{
			public HashSet<IVolumeInstance> Current = new HashSet<IVolumeInstance>();
			public HashSet<IVolumeInstance> Next = new HashSet<IVolumeInstance>();
		}

		private readonly Dictionary<object, TrackingState> trackedTargets
			= new Dictionary<object, TrackingState>();

		public VolumeRegistry()
			: this(new AABB3(new Vector3(-64f), new Vector3(64f)))
		{
		}

		public VolumeRegistry(
			in AABB3 initialRootBounds,
			int maxDepth = 8,
			int maxValuesPerNode = 8,
			float looseness = 0.25f)
		{
			index = new LooseOctree3D<IVolumeInstance>(
				initialRootBounds,
				maxDepth,
				maxValuesPerNode,
				looseness);
		}

		/// <inheritdoc/>
		public int Count => index.Count;

		/// <inheritdoc/>
		public int TrackedTargetCount => trackedTargets.Count;

		#region Registration

		/// <inheritdoc/>
		public void Add(IVolumeInstance instance)
		{
			if (instance == null)
				throw new ArgumentNullException(nameof(instance));

			ThrowIfQueryActive();

			index.Insert(instance, instance.GetWorldBounds());
		}

		/// <inheritdoc/>
		public bool Remove(IVolumeInstance instance)
		{
			if (instance == null)
				return false;

			ThrowIfQueryActive();

			return index.Remove(instance);
		}

		/// <inheritdoc/>
		public bool Update(IVolumeInstance instance)
		{
			if (instance == null)
				return false;

			ThrowIfQueryActive();

			return index.Update(instance, instance.GetWorldBounds());
		}

		/// <inheritdoc/>
		public bool Contains(IVolumeInstance instance)
		{
			if (instance == null)
				return false;

			return index.Contains(instance);
		}

		/// <inheritdoc/>
		public void Clear()
		{
			ThrowIfQueryActive();

			index.Clear();

			foreach (var pair in trackedTargets)
			{
				pair.Value.Current.Clear();
				pair.Value.Next.Clear();
			}
		}

		#endregion

		#region Queries

		/// <inheritdoc/>
		public void QueryPoint<TVisitor>(Vector3 point, ref TVisitor visitor)
			where TVisitor : IVolumeQueryVisitor
		{
			var entries = RentBuffer();

			activeQueries++;

			try
			{
				var pointBounds = AABB3.FromCenterRadius(point, 0f);

				var gather = new PointGatherVisitor
				{
					Point = point,
					Results = entries,
				};

				index.Query(pointBounds, ref gather);

				SortByPriorityDescending(entries);

				for (int i = 0; i < entries.Count; i++)
				{
					if (!visitor.Visit(entries[i].Instance))
						break;
				}
			}
			finally
			{
				activeQueries--;

				ReturnBuffer(entries);
			}
		}

		/// <inheritdoc/>
		public void QueryAABB<TVisitor>(in AABB3 bounds, ref TVisitor visitor)
			where TVisitor : IVolumeQueryVisitor
		{
			var entries = RentBuffer();

			activeQueries++;

			try
			{
				var gather = new BoxGatherVisitor
				{
					QueryBounds = bounds,
					Results = entries,
				};

				index.Query(bounds, ref gather);

				for (int i = 0; i < entries.Count; i++)
				{
					if (!visitor.Visit(entries[i].Instance))
						break;
				}
			}
			finally
			{
				activeQueries--;

				ReturnBuffer(entries);
			}
		}

		#endregion

		#region Tracking

		/// <inheritdoc/>
		public void TrackTarget(object target)
		{
			if (target == null)
				throw new ArgumentNullException(nameof(target));

			if (trackedTargets.ContainsKey(target))
				return;

			trackedTargets.Add(target, new TrackingState());
		}

		/// <inheritdoc/>
		public bool UntrackTarget(object target)
		{
			if (target == null)
				return false;

			return trackedTargets.Remove(target);
		}

		/// <inheritdoc/>
		public bool IsTracked(object target)
		{
			if (target == null)
				return false;

			return trackedTargets.ContainsKey(target);
		}

		/// <inheritdoc/>
		public void UpdateTracking<TTarget>(
			IReadOnlyList<VolumeTargetSample<TTarget>> targets,
			IVolumeTrackingListener<TTarget> listener)
		{
			if (targets == null)
				throw new ArgumentNullException(nameof(targets));

			if (listener == null)
				throw new ArgumentNullException(nameof(listener));

			var entries = RentBuffer();

			activeQueries++;

			try
			{
				for (int t = 0; t < targets.Count; t++)
				{
					TTarget target = targets[t].Target;

					if (target == null || !trackedTargets.TryGetValue(target, out var state))
						continue;

					Vector3 position = targets[t].Position;

					// The rented buffer spans the batch, but each target's gather is independent.
					entries.Clear();

					var pointBounds = AABB3.FromCenterRadius(position, 0f);

					var gather = new PointGatherVisitor
					{
						Point = position,
						Results = entries,
					};

					index.Query(pointBounds, ref gather);

					var next = state.Next;

					next.Clear();

					for (int i = 0; i < entries.Count; i++)
						next.Add(entries[i].Instance);

					// Exits: in Current but not in Next (this also covers instances
					// removed from the registry since the last update — a removal can
					// never reappear in a gather).
					foreach (var instance in state.Current)
					{
						if (!next.Contains(instance))
							listener.OnExitedVolume(target, instance);
					}

					// Enters: in Next but not in Current.
					foreach (var instance in next)
					{
						if (!state.Current.Contains(instance))
							listener.OnEnteredVolume(target, instance);
					}

					// Swap: Next becomes the new Current.
					state.Next = state.Current;
					state.Current = next;
				}
			}
			finally
			{
				activeQueries--;

				ReturnBuffer(entries);
			}
		}

		#endregion

		#region Internals

		private struct QueryEntry
		{
			public IVolumeInstance Instance;
			public int Priority;
			public int Sequence;
		}

		private struct PointGatherVisitor
			: ISpatialQueryVisitor<IVolumeInstance, AABB3, Vector3>
		{
			public Vector3 Point;
			public List<QueryEntry> Results;

			public bool Visit(IVolumeInstance instance, in AABB3 bounds)
			{
				// Narrow phase: exact shape containment.
				if (instance.ContainsPoint(Point))
				{
					Results.Add(new QueryEntry
					{
						Instance = instance,
						Priority = instance.Priority,
						Sequence = Results.Count,
					});
				}

				return true;
			}
		}

		private struct BoxGatherVisitor
			: ISpatialQueryVisitor<IVolumeInstance, AABB3, Vector3>
		{
			public AABB3 QueryBounds;
			public List<QueryEntry> Results;

			public bool Visit(IVolumeInstance instance, in AABB3 bounds)
			{
				// Narrow phase: transform the world query box through the interface for
				// every implementation, then conservatively classify its local AABB.
				EVolumeClassification classification = ClassifyWorldAABB(instance, QueryBounds);

				if (classification == EVolumeClassification.Outside)
					return true;

				Results.Add(new QueryEntry
				{
					Instance = instance,
					Priority = instance.Priority,
					Sequence = Results.Count,
				});

				return true;
			}

			private static EVolumeClassification ClassifyWorldAABB(
				IVolumeInstance instance,
				in AABB3 worldBounds)
			{
				Vector3 min = new Vector3(float.MaxValue);
				Vector3 max = new Vector3(float.MinValue);

				for (int i = 0; i < 8; i++)
				{
					Vector3 corner = new Vector3(
						(i & 1) == 0 ? worldBounds.Min.X : worldBounds.Max.X,
						(i & 2) == 0 ? worldBounds.Min.Y : worldBounds.Max.Y,
						(i & 4) == 0 ? worldBounds.Min.Z : worldBounds.Max.Z);

					Vector3 local = instance.WorldToLocal(corner);

					min = Vector3.Min(min, local);
					max = Vector3.Max(max, local);
				}

				return instance.Shape.Classify(new AABB3(min, max));
			}
		}

		/// <summary>
		/// Insertion sort (stable, allocation-free, in place). Result sets are small
		/// (dozens of overlapping volumes); stability preserves registration order
		/// for equal priorities.
		/// </summary>
		private static void SortByPriorityDescending(List<QueryEntry> entries)
		{
			for (int i = 1; i < entries.Count; i++)
			{
				QueryEntry entry = entries[i];

				int j = i - 1;

				// Stable: strictly greater priority moves ahead; ties keep sequence order.
				while (j >= 0 && entries[j].Priority < entry.Priority)
				{
					entries[j + 1] = entries[j];
					j--;
				}

				entries[j + 1] = entry;
			}
		}

		private List<QueryEntry> RentBuffer()
		{
			return queryBufferPool.Count > 0
				? queryBufferPool.Pop()
				: new List<QueryEntry>(DefaultResultCapacity);
		}

		private void ReturnBuffer(List<QueryEntry> entries)
		{
			entries.Clear();
			queryBufferPool.Push(entries);
		}

		private void ThrowIfQueryActive()
		{
			if (activeQueries > 0)
				throw new InvalidOperationException(
					"[VolumeRegistry] Cannot modify the registry during an active query");
		}

		#endregion
	}
}
