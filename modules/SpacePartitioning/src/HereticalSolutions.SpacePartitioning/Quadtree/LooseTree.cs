using System;
using System.Collections.Generic;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Loose quadtree/octree over the ops-witness pattern, dimension-generic.
	/// - Loose node bounds (tight × (1+looseness)) keep object moves cheap.
	/// - Root auto-grows by doubling toward out-of-bounds inserts (no throwing).
	/// - Nodes are free-list pooled; child references are reset on release.
	/// - Values straddling child boundaries stay in the parent node.
	/// </summary>
	public class LooseTree<TValue, TBounds, TVector, TOps>
		: ISpatialIndex<TValue, TBounds, TVector>,
		  ISpatialRaycaster<TValue, TBounds, TVector>
		where TOps : struct, IBoundsOps<TBounds, TVector>
		where TBounds : struct
		where TVector : struct
	{
		private sealed class ValueRecord
		{
			public TValue Value;
			public TBounds Bounds;
			public Node Owner;
		}

		private sealed class Node
		{
			/// <summary>Loose bounds used for query pruning and child selection.</summary>
			public TBounds LooseBounds;

			/// <summary>Tight cell bounds used for splitting.</summary>
			public TBounds TightBounds;

			public int Depth;

			public Node[] Children;          // length 2^dims; null until split

			public List<ValueRecord> Values; // lazily allocated

			public void Reset()
			{
				LooseBounds = default;
				TightBounds = default;
				Depth = 0;

				// CRITICAL: drop child references entirely so released nodes neither
				// resurrect disposed children (legacy defect S5) nor look "split".
				Children = null;

				if (Values != null)
					Values.Clear();
			}
		}

		private readonly TOps ops;
		private readonly float looseness;
		private readonly int maxDepth;
		private readonly int maxValuesPerNode;
		private readonly int childCount;

		private readonly Dictionary<TValue, ValueRecord> records;
		private readonly Stack<Node> nodePool;

		private Node root;

		private int version;
		private int activeQueries;

		public LooseTree(
			in TBounds initialRootBounds,
			int maxDepth = 8,
			int maxValuesPerNode = 8,
			float looseness = 0.25f,
			IEqualityComparer<TValue> comparer = null)
		{
			if (maxDepth < 1)
				throw new ArgumentOutOfRangeException(nameof(maxDepth));
			if (maxValuesPerNode < 1)
				throw new ArgumentOutOfRangeException(nameof(maxValuesPerNode));

			ops = new TOps();

			this.looseness = looseness;
			this.maxDepth = maxDepth;
			this.maxValuesPerNode = maxValuesPerNode;
			this.childCount = 1 << ops.Dimensions;

			records = new Dictionary<TValue, ValueRecord>(comparer ?? EqualityComparer<TValue>.Default);
			nodePool = new Stack<Node>();

			root = CreateNode(initialRootBounds, 0);
		}

		public int Count => records.Count;

		#region ISpatialIndex

		public void Insert(TValue value, in TBounds bounds)
		{
			if (!TryInsert(value, bounds))
				throw new InvalidOperationException(
					$"[LooseTree] Value '{value}' is already registered");
		}

		public bool TryInsert(TValue value, in TBounds bounds)
		{
			ThrowIfQueryActive();

			if (records.ContainsKey(value))
				return false;

			EnsureRootContains(bounds);

			var record = new ValueRecord { Value = value, Bounds = bounds };

			InsertInto(root, record);

			records.Add(value, record);

			version++;

			return true;
		}

		public bool Remove(TValue value)
		{
			ThrowIfQueryActive();

			if (!records.TryGetValue(value, out var record))
				return false;

			record.Owner.Values.Remove(record);
			record.Owner = null;

			records.Remove(value);

			version++;

			return true;
		}

		public bool Update(TValue value, in TBounds bounds)
		{
			ThrowIfQueryActive();

			if (!records.TryGetValue(value, out var record))
				return false;

			// Fast path: the owning node's loose bounds still fully contain the new bounds —
			// no reinsertion needed (this is what looseness buys).
			if (record.Owner != null && ops.Contains(record.Owner.LooseBounds, bounds))
			{
				record.Bounds = bounds;
				version++;
				return true;
			}

			record.Owner.Values.Remove(record);
			record.Owner = null;

			record.Bounds = bounds;

			EnsureRootContains(bounds);

			InsertInto(root, record);

			version++;

			return true;
		}

		public bool TryGetBounds(TValue value, out TBounds bounds)
		{
			if (records.TryGetValue(value, out var record))
			{
				bounds = record.Bounds;
				return true;
			}

			bounds = default;
			return false;
		}

		public bool Contains(TValue value) => records.ContainsKey(value);

		public void Clear()
		{
			ThrowIfQueryActive();

			records.Clear();

			ReleaseSubtree(root);

			root = null;

			version++;
		}

		public void Query<TVisitor>(in TBounds area, ref TVisitor visitor)
			where TVisitor : ISpatialQueryVisitor<TValue, TBounds, TVector>
		{
			if (root == null)
				return;

			int startVersion = version;
			activeQueries++;

			try
			{
				QueryNode(root, area, ref visitor);
			}
			finally
			{
				activeQueries--;
			}

			ThrowIfModifiedDuringQuery(startVersion);
		}

		public int Query(in TBounds area, TValue[] results)
		{
			var bufferVisitor = new BufferVisitor { Results = results, Written = 0 };

			Query(area, ref bufferVisitor);

			return bufferVisitor.Written;
		}

		#endregion

		#region Raycast

		public void Raycast<TVisitor>(
			in TVector origin,
			in TVector direction,
			float maxLength,
			ref TVisitor visitor)
			where TVisitor : ISpatialRaycastVisitor<TValue, TBounds, TVector>
		{
			if (root == null)
				return;

			int startVersion = version;
			activeQueries++;

			try
			{
				RaycastNode(root, origin, direction, maxLength, ref visitor);
			}
			finally
			{
				activeQueries--;
			}

			ThrowIfModifiedDuringQuery(startVersion);
		}

		private bool RaycastNode<TVisitor>(
			Node node,
			in TVector origin,
			in TVector direction,
			float maxLength,
			ref TVisitor visitor)
			where TVisitor : ISpatialRaycastVisitor<TValue, TBounds, TVector>
		{
			if (!ops.RayIntersect(node.LooseBounds, origin, direction, out float nodeT)
				|| nodeT > maxLength)
				return true;

			if (node.Values != null)
			{
				for (int i = 0; i < node.Values.Count; i++)
				{
					var record = node.Values[i];

					if (ops.RayIntersect(record.Bounds, origin, direction, out float t)
						&& t <= maxLength)
					{
						if (!visitor.Visit(record.Value, record.Bounds, t))
							return false;
					}
				}
			}

			if (node.Children != null)
			{
				for (int i = 0; i < node.Children.Length; i++)
				{
					var child = node.Children[i];

					if (child != null
						&& !RaycastNode(child, origin, direction, maxLength, ref visitor))
						return false;
				}
			}

			return true;
		}

		#endregion

		#region Debug / introspection

		/// <summary>Node visitor for gizmo/debug rendering.</summary>
		public interface INodeVisitor
		{
			void VisitNode(in TBounds looseBounds, int depth, int valueCount);
		}

		public void VisitNodes<TNodeVisitor>(ref TNodeVisitor nodeVisitor)
			where TNodeVisitor : INodeVisitor
		{
			if (root == null)
				return;

			VisitNodesRecursive(root, ref nodeVisitor);
		}

		private void VisitNodesRecursive<TNodeVisitor>(Node node, ref TNodeVisitor nodeVisitor)
			where TNodeVisitor : INodeVisitor
		{
			nodeVisitor.VisitNode(node.LooseBounds, node.Depth, node.Values?.Count ?? 0);

			if (node.Children == null)
				return;

			for (int i = 0; i < node.Children.Length; i++)
				if (node.Children[i] != null)
					VisitNodesRecursive(node.Children[i], ref nodeVisitor);
		}

		#endregion

		#region Internals

		private void InsertInto(Node node, ValueRecord record)
		{
			if (node.Depth < maxDepth)
			{
				EnsureSplit(node);

				int childIndex = GetChildIndexContaining(node, record.Bounds);

				if (childIndex >= 0)
				{
					InsertInto(node.Children[childIndex], record);
					return;
				}
			}

			if (node.Values == null)
				node.Values = new List<ValueRecord>(maxValuesPerNode + 1);

			node.Values.Add(record);
			record.Owner = node;
		}

		private void EnsureSplit(Node node)
		{
			if (node.Children != null)
				return;

			node.Children = new Node[childCount];

			TVector center = ops.Center(node.TightBounds);

			for (int i = 0; i < childCount; i++)
			{
				TVector childMin = GetMin(node.TightBounds);
				TVector childMax = GetMax(node.TightBounds);

				for (int axis = 0; axis < ops.Dimensions; axis++)
				{
					float c = ops.GetComponent(center, axis);
					bool high = ((i >> axis) & 1) != 0;

					if (high)
						childMin = ops.WithComponent(childMin, axis, c);
					else
						childMax = ops.WithComponent(childMax, axis, c);
				}

				node.Children[i] = CreateNode(ops.Create(childMin, childMax), node.Depth + 1);
			}

			// Redistribute values into children where possible.
			if (node.Values != null)
			{
				var staying = new List<ValueRecord>(node.Values.Count);
				var moving = new List<ValueRecord>();

				foreach (var record in node.Values)
				{
					int childIndex = GetChildIndexContaining(node, record.Bounds);

					if (childIndex >= 0)
						moving.Add(record);
					else
						staying.Add(record);
				}

				node.Values.Clear();
				node.Values.AddRange(staying);

				foreach (var record in moving)
					InsertInto(node.Children[GetChildIndexContaining(node, record.Bounds)], record);
			}
		}

		/// <summary>
		/// Returns the index of the child whose TIGHT bounds fully contain the value,
		/// or -1 if it straddles boundaries (stays in parent).
		/// </summary>
		private int GetChildIndexContaining(Node node, in TBounds bounds)
		{
			if (node.Children == null)
				return -1;

			TVector center = ops.Center(node.TightBounds);

			int index = 0;

			for (int axis = 0; axis < ops.Dimensions; axis++)
			{
				float c = ops.GetComponent(center, axis);

				float min = ops.GetMin(bounds, axis);
				float max = ops.GetMax(bounds, axis);

				if (max <= c)
				{
					// low side: bit stays 0
				}
				else if (min >= c)
				{
					index |= 1 << axis;
				}
				else
				{
					return -1; // straddles the split plane
				}
			}

			return index;
		}

		private bool QueryNode<TVisitor>(Node node, in TBounds area, ref TVisitor visitor)
			where TVisitor : ISpatialQueryVisitor<TValue, TBounds, TVector>
		{
			if (!ops.Intersects(node.LooseBounds, area))
				return true;

			if (node.Values != null)
			{
				for (int i = 0; i < node.Values.Count; i++)
				{
					var record = node.Values[i];

					if (ops.Intersects(record.Bounds, area)
						&& !visitor.Visit(record.Value, record.Bounds))
						return false;
				}
			}

			if (node.Children != null)
			{
				for (int i = 0; i < node.Children.Length; i++)
				{
					var child = node.Children[i];

					if (child != null
						&& !QueryNode(child, area, ref visitor))
						return false;
				}
			}

			return true;
		}

		private void EnsureRootContains(in TBounds bounds)
		{
			if (root == null)
			{
				root = CreateNode(bounds, 0);
				return;
			}

			while (!ops.Contains(root.TightBounds, bounds))
			{
				TBounds grown = GrowToward(root.TightBounds, bounds);

				var newRoot = CreateNode(grown, 0);

				// Depths of the old subtree are now stale; simplest correct approach is to
				// re-collect all records and reinsert them into the fresh root.
				if (root != null)
				{
					var allRecords = new List<ValueRecord>(records.Count + 1);
					CollectRecords(root, allRecords);
					ReleaseSubtree(root);

					foreach (var record in allRecords)
					{
						record.Owner = null;
						InsertInto(newRoot, record);
					}
				}

				root = newRoot;
			}
		}

		private TBounds GrowToward(TBounds current, in TBounds target)
		{
			TVector size = GetSize(current);
			TVector cMin = GetMin(current);
			TVector cMax = GetMax(current);
			TVector tMin = GetMin(target);
			TVector tMax = GetMax(target);

			TVector newMin = cMin;
			TVector newMax = cMax;

			for (int axis = 0; axis < ops.Dimensions; axis++)
			{
				float axisSize = ops.GetComponent(size, axis);
				float min = ops.GetComponent(cMin, axis);
				float max = ops.GetComponent(cMax, axis);
				float tmin = ops.GetComponent(tMin, axis);
				float tmax = ops.GetComponent(tMax, axis);

				while (min > tmin) { min -= axisSize; axisSize *= 2f; }
				while (max < tmax) { max += axisSize; axisSize *= 2f; }

				newMin = ops.WithComponent(newMin, axis, min);
				newMax = ops.WithComponent(newMax, axis, max);
			}

			return ops.Create(newMin, newMax);
		}

		private Node CreateNode(in TBounds tightBounds, int depth)
		{
			Node node = nodePool.Count > 0 ? nodePool.Pop() : new Node();

			node.TightBounds = tightBounds;
			node.LooseBounds = ops.Expand(tightBounds, GetSizeMagnitude(tightBounds) * looseness);
			node.Depth = depth;

			return node;
		}

		private void ReleaseSubtree(Node node)
		{
			if (node.Children != null)
			{
				for (int i = 0; i < node.Children.Length; i++)
				{
					if (node.Children[i] != null)
					{
						ReleaseSubtree(node.Children[i]);
						node.Children[i] = null;
					}
				}
			}

			node.Reset();
			nodePool.Push(node);
		}

		private void CollectRecords(Node node, List<ValueRecord> destination)
		{
			if (node.Values != null)
				destination.AddRange(node.Values);

			if (node.Children != null)
				for (int i = 0; i < node.Children.Length; i++)
					if (node.Children[i] != null)
						CollectRecords(node.Children[i], destination);
		}

		private float GetSizeMagnitude(in TBounds bounds)
		{
			float sum = 0f;

			for (int axis = 0; axis < ops.Dimensions; axis++)
			{
				float extent = ops.GetMax(bounds, axis) - ops.GetMin(bounds, axis);
				sum += extent * extent;
			}

			return (float)Math.Sqrt(sum);
		}

		private TVector GetMin(in TBounds bounds)
		{
			TVector v = default;
			for (int axis = 0; axis < ops.Dimensions; axis++)
				v = ops.WithComponent(v, axis, ops.GetMin(bounds, axis));
			return v;
		}

		private TVector GetMax(in TBounds bounds)
		{
			TVector v = default;
			for (int axis = 0; axis < ops.Dimensions; axis++)
				v = ops.WithComponent(v, axis, ops.GetMax(bounds, axis));
			return v;
		}

		private TVector GetSize(in TBounds bounds)
		{
			TVector v = default;
			for (int axis = 0; axis < ops.Dimensions; axis++)
				v = ops.WithComponent(v, axis, ops.GetMax(bounds, axis) - ops.GetMin(bounds, axis));
			return v;
		}

		private void ThrowIfQueryActive()
		{
			if (activeQueries > 0)
				throw new InvalidOperationException(
					"[LooseTree] Cannot modify the index during an active query");
		}

		private void ThrowIfModifiedDuringQuery(int startVersion)
		{
#if DEBUG
			if (version != startVersion)
				throw new InvalidOperationException(
					"[LooseTree] The index was modified during a query");
#endif
		}

		private struct BufferVisitor : ISpatialQueryVisitor<TValue, TBounds, TVector>
		{
			public TValue[] Results;
			public int Written;

			public bool Visit(TValue value, in TBounds bounds)
			{
				if (Written >= Results.Length)
					return false;

				Results[Written++] = value;
				return true;
			}
		}

		#endregion
	}
}
