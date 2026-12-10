using System;
using System.Collections.Generic;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// KD-tree over AABBs (2D and 3D via the ops-witness pattern).
	/// Median-split by bounds center along the node's longest axis; values straddling the
	/// split plane stay in the node. Semi-dynamic: inserts that would exceed the rebalance
	/// depth trigger a subtree rebuild. Best for point k-NN and fast raycasts.
	/// </summary>
	public class KDTree<TValue, TBounds, TVector, TOps>
		: ISpatialIndex<TValue, TBounds, TVector>,
		  ISpatialRaycaster<TValue, TBounds, TVector>,
		  ISpatialKNearest<TValue, TBounds, TVector>
		where TOps : struct, IBoundsOps<TBounds, TVector>
		where TBounds : struct
		where TVector : struct
	{
		private sealed class Node
		{
			public TBounds Bounds;    // union of all values in the subtree
			public Node Left;
			public Node Right;
			public int SplitAxis;
			public float SplitPoint;
			public List<Record> Values; // straddlers / leaf payload
		}

		private sealed class Record
		{
			public TValue Value;
			public TBounds Bounds;
		}

		private readonly TOps ops;
		private readonly int leafSize;
		private readonly int rebalanceDepth;

		private readonly Dictionary<TValue, Record> records;

		private Node root;
		private int treeDepth;

		private int version;
		private int activeQueries;

		public KDTree(
			int leafSize = 8,
			int rebalanceDepth = 24,
			IEqualityComparer<TValue> comparer = null)
		{
			ops = new TOps();

			this.leafSize = Math.Max(1, leafSize);
			this.rebalanceDepth = Math.Max(4, rebalanceDepth);

			records = new Dictionary<TValue, Record>(comparer ?? EqualityComparer<TValue>.Default);
		}

		public int Count => records.Count;

		#region ISpatialIndex

		public void Insert(TValue value, in TBounds bounds)
		{
			if (!TryInsert(value, bounds))
				throw new InvalidOperationException(
					$"[KDTree] Value '{value}' is already registered");
		}

		public bool TryInsert(TValue value, in TBounds bounds)
		{
			ThrowIfQueryActive();

			if (records.ContainsKey(value))
				return false;

			var record = new Record { Value = value, Bounds = bounds };

			records.Add(value, record);

			if (root == null)
			{
				root = new Node { Bounds = bounds, Values = new List<Record> { record } };
				treeDepth = 1;

				version++;
				return true;
			}

			// Descend to the leaf/stopping node, then check depth budget.
			InsertRecursive(root, record, 1);

			treeDepth++;

			if (treeDepth > rebalanceDepth)
				Rebuild();

			version++;

			return true;
		}

		public bool Remove(TValue value)
		{
			ThrowIfQueryActive();

			if (!records.Remove(value))
				return false;

			// KD removal is structural; simplest correct approach: full rebuild.
			Rebuild();

			version++;

			return true;
		}

		public bool Update(TValue value, in TBounds bounds)
		{
			ThrowIfQueryActive();

			if (!records.TryGetValue(value, out var record))
				return false;

			record.Bounds = bounds;

			Rebuild();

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
			root = null;
			treeDepth = 0;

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
				QueryRecursive(root, area, ref visitor);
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

		/// <summary>
		/// Visits hits in increasing t (near subtree before far subtree at each split).
		/// </summary>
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
				RaycastRecursive(root, origin, direction, maxLength, ref visitor);
			}
			finally
			{
				activeQueries--;
			}

			ThrowIfModifiedDuringQuery(startVersion);
		}

		private bool RaycastRecursive<TVisitor>(
			Node node,
			in TVector origin,
			in TVector direction,
			float maxLength,
			ref TVisitor visitor)
			where TVisitor : ISpatialRaycastVisitor<TValue, TBounds, TVector>
		{
			if (!ops.RayIntersect(node.Bounds, origin, direction, out float nodeT)
				|| nodeT > maxLength)
				return true;

			if (node.Values != null)
			{
				for (int i = 0; i < node.Values.Count; i++)
				{
					var record = node.Values[i];

					if (ops.RayIntersect(record.Bounds, origin, direction, out float t)
						&& t <= maxLength
						&& !visitor.Visit(record.Value, record.Bounds, t))
						return false;
				}
			}

			if (node.Left == null)
				return true;

			// Visit the near subtree first.
			float originOnAxis = ops.GetComponent(origin, node.SplitAxis);
			float directionOnAxis = ops.GetComponent(direction, node.SplitAxis);

			Node near;
			Node far;

			if (originOnAxis < node.SplitPoint
				|| (Math.Abs(directionOnAxis) < 1e-8f && originOnAxis < node.SplitPoint))
			{
				near = node.Left;
				far = node.Right;
			}
			else
			{
				near = node.Right;
				far = node.Left;
			}

			if (!RaycastRecursive(near, origin, direction, maxLength, ref visitor))
				return false;

			return RaycastRecursive(far, origin, direction, maxLength, ref visitor);
		}

		#endregion

		#region k-nearest

		public int KNearest(in TVector point, int k, TValue[] results)
		{
			if (k <= 0 || root == null || results.Length == 0)
				return 0;

			k = Math.Min(k, results.Length);

			var bestValues = new TValue[k];
			var bestDistances = new float[k];
			int bestCount = 0;

			KNearestRecursive(root, point, k, bestValues, bestDistances, ref bestCount);

			// Extract max-heap into ascending order.
			int count = bestCount;

			for (int i = count - 1; i >= 0; i--)
			{
				results[i] = bestValues[0];
				bestValues[0] = bestValues[i];
				bestDistances[0] = bestDistances[i];

				HeapifyDown(bestValues, bestDistances, i);
			}

			return count;
		}

		private void KNearestRecursive(
			Node node,
			in TVector point,
			int k,
			TValue[] bestValues,
			float[] bestDistances,
			ref int bestCount)
		{
			float nodeDistance = DistanceToBounds(point, node.Bounds);

			if (bestCount == k && nodeDistance >= bestDistances[0])
				return; // whole subtree is farther than the worst of the best

			if (node.Values != null)
			{
				for (int i = 0; i < node.Values.Count; i++)
				{
					var record = node.Values[i];

					float distance = ops.DistanceSquared(ops.Center(record.Bounds), point);

					if (bestCount < k)
					{
						HeapPush(bestValues, bestDistances, ref bestCount, record.Value, distance);
					}
					else if (distance < bestDistances[0])
					{
						bestValues[0] = record.Value;
						bestDistances[0] = distance;
						HeapifyDown(bestValues, bestDistances, bestCount);
					}
				}
			}

			if (node.Left == null)
				return;

			float pointOnAxis = ops.GetComponent(point, node.SplitAxis);

			Node near = pointOnAxis < node.SplitPoint ? node.Left : node.Right;
			Node far = pointOnAxis < node.SplitPoint ? node.Right : node.Left;

			KNearestRecursive(near, point, k, bestValues, bestDistances, ref bestCount);
			KNearestRecursive(far, point, k, bestValues, bestDistances, ref bestCount);
		}

		private float DistanceToBounds(in TVector point, in TBounds bounds)
		{
			float sum = 0f;

			for (int axis = 0; axis < ops.Dimensions; axis++)
			{
				float p = ops.GetComponent(point, axis);
				float min = ops.GetMin(bounds, axis);
				float max = ops.GetMax(bounds, axis);

				float d = p < min ? min - p : p > max ? p - max : 0f;

				sum += d * d;
			}

			return sum;
		}

		private static void HeapPush(
			TValue[] values, float[] distances, ref int count, TValue value, float distance)
		{
			int i = count++;

			values[i] = value;
			distances[i] = distance;

			while (i > 0)
			{
				int parent = (i - 1) >> 1;

				if (distances[parent] >= distances[i])
					break;

				(values[parent], values[i]) = (values[i], values[parent]);
				(distances[parent], distances[i]) = (distances[i], distances[parent]);

				i = parent;
			}
		}

		private static void HeapifyDown(TValue[] values, float[] distances, int count)
		{
			int i = 0;

			while (true)
			{
				int left = (i << 1) + 1;
				int right = left + 1;
				int largest = i;

				if (left < count && distances[left] > distances[largest])
					largest = left;

				if (right < count && distances[right] > distances[largest])
					largest = right;

				if (largest == i)
					return;

				(values[largest], values[i]) = (values[i], values[largest]);
				(distances[largest], distances[i]) = (distances[i], distances[largest]);

				i = largest;
			}
		}

		#endregion

		#region Internals

		private void InsertRecursive(Node node, Record record, int depth)
		{
			node.Bounds = ops.Encapsulate(node.Bounds, record.Bounds);

			if (node.Left == null)
			{
				// Leaf: accumulate or split.
				if (node.Values == null)
					node.Values = new List<Record>(leafSize + 1);

				node.Values.Add(record);

				if (node.Values.Count > leafSize && depth < rebalanceDepth)
					Split(node);

				return;
			}

			// Interior: route by split plane; straddlers stay here.
			float min = ops.GetMin(record.Bounds, node.SplitAxis);
			float max = ops.GetMax(record.Bounds, node.SplitAxis);

			bool goesLeft = max <= node.SplitPoint;
			bool goesRight = min >= node.SplitPoint;

			if (goesLeft == goesRight)
			{
				// Straddles the split plane — stays at this node.
				if (node.Values == null)
					node.Values = new List<Record>();

				node.Values.Add(record);
				return;
			}

			InsertRecursive(goesLeft ? node.Left : node.Right, record, depth + 1);
		}

		private void Split(Node node)
		{
			int axis = ops.LongestAxis(node.Bounds);

			// Median of centers along the axis.
			var centers = new float[node.Values.Count];

			for (int i = 0; i < centers.Length; i++)
				centers[i] = ops.GetComponent(ops.Center(node.Values[i].Bounds), axis);

			Array.Sort(centers);

			float median = centers[centers.Length / 2];

			node.SplitAxis = axis;
			node.SplitPoint = median;

			node.Left = new Node { Bounds = default };
			node.Right = new Node { Bounds = default };

			bool leftAny = false;
			bool rightAny = false;

			var staying = new List<Record>();

			foreach (var record in node.Values)
			{
				float min = ops.GetMin(record.Bounds, axis);
				float max = ops.GetMax(record.Bounds, axis);

				if (max <= median)
				{
					node.Left.Bounds = leftAny
						? ops.Encapsulate(node.Left.Bounds, record.Bounds)
						: record.Bounds;

					leftAny = true;

					if (node.Left.Values == null)
						node.Left.Values = new List<Record>();

					node.Left.Values.Add(record);
				}
				else if (min >= median)
				{
					node.Right.Bounds = rightAny
						? ops.Encapsulate(node.Right.Bounds, record.Bounds)
						: record.Bounds;

					rightAny = true;

					if (node.Right.Values == null)
						node.Right.Values = new List<Record>();

					node.Right.Values.Add(record);
				}
				else
				{
					staying.Add(record);
				}
			}

			node.Values = staying.Count > 0 ? staying : null;

			// Degenerate split (all values on one side): undo the split.
			if (!leftAny || !rightAny)
			{
				var merged = new List<Record>();

				if (leftAny && node.Left.Values != null)
					merged.AddRange(node.Left.Values);

				if (rightAny && node.Right.Values != null)
					merged.AddRange(node.Right.Values);

				if (node.Values != null)
					merged.AddRange(node.Values);

				node.Values = merged;

				node.Left = null;
				node.Right = null;
			}
		}

		private void Rebuild()
		{
			var all = new List<Record>(records.Values);

			root = BuildNode(all, 0);
			treeDepth = ComputeDepth(root);
		}

		private Node BuildNode(List<Record> subset, int depth)
		{
			if (subset.Count == 0)
				return null;

			TBounds bounds = subset[0].Bounds;

			for (int i = 1; i < subset.Count; i++)
				bounds = ops.Encapsulate(bounds, subset[i].Bounds);

			var node = new Node { Bounds = bounds };

			if (subset.Count <= leafSize || depth >= rebalanceDepth)
			{
				node.Values = new List<Record>(subset);
				return node;
			}

			int axis = ops.LongestAxis(bounds);

			var centers = new float[subset.Count];

			for (int i = 0; i < centers.Length; i++)
				centers[i] = ops.GetComponent(ops.Center(subset[i].Bounds), axis);

			Array.Sort(centers);

			float median = centers[centers.Length / 2];

			node.SplitAxis = axis;
			node.SplitPoint = median;

			var left = new List<Record>();
			var right = new List<Record>();
			var staying = new List<Record>();

			foreach (var record in subset)
			{
				float min = ops.GetMin(record.Bounds, axis);
				float max = ops.GetMax(record.Bounds, axis);

				if (max <= median)
					left.Add(record);
				else if (min >= median)
					right.Add(record);
				else
					staying.Add(record);
			}

			if (left.Count == 0 || right.Count == 0)
			{
				// Degenerate split — keep everything here.
				node.Values = new List<Record>(subset);
				return node;
			}

			node.Values = staying.Count > 0 ? staying : null;
			node.Left = BuildNode(left, depth + 1);
			node.Right = BuildNode(right, depth + 1);

			return node;
		}

		private int ComputeDepth(Node node)
		{
			if (node == null)
				return 0;

			if (node.Left == null)
				return 1;

			return 1 + Math.Max(ComputeDepth(node.Left), ComputeDepth(node.Right));
		}

		private bool QueryRecursive<TVisitor>(Node node, in TBounds area, ref TVisitor visitor)
			where TVisitor : ISpatialQueryVisitor<TValue, TBounds, TVector>
		{
			if (node == null || !ops.Intersects(node.Bounds, area))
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

			return QueryRecursive(node.Left, area, ref visitor)
				&& QueryRecursive(node.Right, area, ref visitor);
		}

		private void ThrowIfQueryActive()
		{
			if (activeQueries > 0)
				throw new InvalidOperationException(
					"[KDTree] Cannot modify the index during an active query");
		}

		private void ThrowIfModifiedDuringQuery(int startVersion)
		{
#if DEBUG
			if (version != startVersion)
				throw new InvalidOperationException(
					"[KDTree] The index was modified during a query");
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

	/// <summary>2D facade.</summary>
	public class KDTree2D<TValue>
		: KDTree<TValue, AABB2, System.Numerics.Vector2, AABB2Ops>
	{
		public KDTree2D(int leafSize = 8, int rebalanceDepth = 24) : base(leafSize, rebalanceDepth) { }
	}

	/// <summary>3D facade.</summary>
	public class KDTree3D<TValue>
		: KDTree<TValue, AABB3, System.Numerics.Vector3, AABB3Ops>
	{
		public KDTree3D(int leafSize = 8, int rebalanceDepth = 24) : base(leafSize, rebalanceDepth) { }
	}
}
