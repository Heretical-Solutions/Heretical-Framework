using System;
using System.Collections.Generic;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Dynamic AABB bounding volume hierarchy (2D and 3D via the ops-witness pattern).
	///
	/// Algorithms adapted from Box2D v3 (src/dynamic_tree.c, MIT, Erin Catto) and
	/// BepuPhysics v2 (BepuPhysics/Trees/Tree.cs, Apache-2.0) per Docs/"Space partitioning
	/// and Grids"/07_FOSS.md. Nodes are index-based (not pointers), pool-allocated from a
	/// free list, and leaves are fattened by a margin so small moves don't restructure
	/// the tree.
	///
	/// Insertion uses the surface-area sibling heuristic; balance is maintained by
	/// AVL-style rotations on insert and by refit balancing on update.
	/// </summary>
	// MODIFICATION NOTICE: Heretical Solutions adapted the referenced algorithms into
	// this generic managed 2D/3D implementation, normalized product identifiers, and
	// added package/query-contract fixes. See THIRD_PARTY_NOTICES.md and the packaged
	// BepuPhysics2/Box2D license texts. Retrospectively reviewed upstream references:
	// BepuPhysics v2 c230dd1178d6f481d8b3f03c0f595f8ad910b725 (Apache-2.0) and
	// Box2D v3 956ce4e1e8acddd05a21102629e268ff9321ec50 (MIT, Erin Catto).
	public class DynamicBVH<TValue, TBounds, TVector, TOps>
		: ISpatialIndex<TValue, TBounds, TVector>,
		  ISpatialRaycaster<TValue, TBounds, TVector>,
		  ISpatialKNearest<TValue, TBounds, TVector>
		where TOps : struct, IBoundsOps<TBounds, TVector>
		where TBounds : struct
		where TVector : struct
	{
		private const int NULL_NODE = -1;

		private struct Node
		{
			/// <summary>Fattened bounds (leaves) or union of children (internal).</summary>
			public TBounds Bounds;

			public int Parent;
			public int Child1;
			public int Child2;

			/// <summary>1 for leaves; internal nodes store 1 + max(child heights).</summary>
			public int Height;

			/// <summary>True when the slot is a leaf holding a value.</summary>
			public bool IsLeaf;

			/// <summary>Next free slot when the node is on the free list.</summary>
			public int Next;
		}

		private readonly TOps ops;

		/// <summary>AABB margin added to leaf bounds (absolute units).</summary>
		private readonly float margin;

		private Node[] nodes;
		private int freeList;
		private int nodeCount;
		private int root;

		/// <summary>Value -> leaf node index.</summary>
		private readonly Dictionary<TValue, int> leaves;

		/// <summary>Value -> tight (unfattened) bounds, for query reporting.</summary>
		private readonly Dictionary<TValue, TBounds> tightBounds;

		private int version;
		private int activeQueries;

		public DynamicBVH(
			int initialCapacity = 64,
			float margin = 0.1f,
			IEqualityComparer<TValue> comparer = null)
		{
			if (initialCapacity < 4)
				initialCapacity = 4;

			ops = new TOps();

			this.margin = margin;

			nodes = new Node[initialCapacity];
			freeList = -1;
			nodeCount = 0;
			root = NULL_NODE;

			leaves = new Dictionary<TValue, int>(comparer ?? EqualityComparer<TValue>.Default);
			tightBounds = new Dictionary<TValue, TBounds>(comparer ?? EqualityComparer<TValue>.Default);
		}

		public int Count => leaves.Count;

		#region ISpatialIndex

		public void Insert(TValue value, in TBounds bounds)
		{
			if (!TryInsert(value, bounds))
				throw new InvalidOperationException(
					$"[DynamicBVH] Value '{value}' is already registered");
		}

		public bool TryInsert(TValue value, in TBounds bounds)
		{
			ThrowIfQueryActive();

			if (leaves.ContainsKey(value))
				return false;

			int leaf = AllocateNode();

			nodes[leaf].Bounds = ops.Expand(bounds, margin);
			nodes[leaf].IsLeaf = true;
			nodes[leaf].Height = 1;
			nodes[leaf].Parent = NULL_NODE;

			leafValues[leaf] = value;

			InsertLeaf(leaf);

			leaves.Add(value, leaf);
			tightBounds.Add(value, bounds);

			version++;

			return true;
		}

		public bool Remove(TValue value)
		{
			ThrowIfQueryActive();

			if (!leaves.TryGetValue(value, out int leaf))
				return false;

			RemoveLeaf(leaf);

			FreeNode(leaf);

			leaves.Remove(value);
			tightBounds.Remove(value);

			version++;

			return true;
		}

		public bool Update(TValue value, in TBounds bounds)
		{
			ThrowIfQueryActive();

			if (!leaves.TryGetValue(value, out int leaf))
				return false;

			tightBounds[value] = bounds;

			TBounds fat = ops.Expand(bounds, margin);

			// Fast path: existing fat bounds still contain the new bounds — just refit up.
			if (ops.Contains(nodes[leaf].Bounds, bounds))
			{
				version++;
				return true;
			}

			RemoveLeaf(leaf);

			nodes[leaf].Bounds = fat;

			InsertLeaf(leaf);

			version++;

			return true;
		}

		public bool TryGetBounds(TValue value, out TBounds bounds)
		{
			return tightBounds.TryGetValue(value, out bounds);
		}

		public bool Contains(TValue value) => leaves.ContainsKey(value);

		public void Clear()
		{
			ThrowIfQueryActive();

			leaves.Clear();
			tightBounds.Clear();

			Array.Clear(nodes, 0, nodeCount);

			freeList = -1;
			nodeCount = 0;
			root = NULL_NODE;

			version++;
		}

		public void Query<TVisitor>(in TBounds area, ref TVisitor visitor)
			where TVisitor : ISpatialQueryVisitor<TValue, TBounds, TVector>
		{
			if (root == NULL_NODE)
				return;

			int startVersion = version;
			activeQueries++;

			try
			{
				var stack = new Stack<int>(64);
				stack.Push(root);

				while (stack.Count > 0)
				{
					int nodeIndex = stack.Pop();
					ref Node node = ref nodes[nodeIndex];

					if (!ops.Intersects(node.Bounds, area))
						continue;

					if (node.IsLeaf)
					{
						// Leaves always hold a value (slots are reset on FreeNode).
						// Report and filter against TIGHT bounds: fat bounds may intersect
						// the area while the tight ones don't.
						TValue value = leafValues[nodeIndex];

						if (ops.Intersects(tightBounds[value], area)
							&& !visitor.Visit(value, tightBounds[value]))
							return;
					}
					else
					{
						stack.Push(node.Child1);
						stack.Push(node.Child2);
					}
				}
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
			if (root == NULL_NODE)
				return;

			int startVersion = version;
			activeQueries++;

			try
			{
				var stack = new Stack<int>(64);
				stack.Push(root);

				while (stack.Count > 0)
				{
					int nodeIndex = stack.Pop();
					ref Node node = ref nodes[nodeIndex];

					if (!ops.RayIntersect(node.Bounds, origin, direction, out _)
						|| !RayWithinMaxLength(node.Bounds, origin, direction, maxLength))
						continue;

					if (node.IsLeaf)
					{
						TValue value = leafValues[nodeIndex];

						if (ops.RayIntersect(tightBounds[value], origin, direction, out float t)
							&& t <= maxLength)
						{
							if (!visitor.Visit(value, tightBounds[value], t))
								return;
						}
					}
					else
					{
						stack.Push(node.Child1);
						stack.Push(node.Child2);
					}
				}
			}
			finally
			{
				activeQueries--;
			}

			ThrowIfModifiedDuringQuery(startVersion);
		}

		private bool RayWithinMaxLength(
			in TBounds bounds, in TVector origin, in TVector direction, float maxLength)
		{
			return ops.RayIntersect(bounds, origin, direction, out float t) && t <= maxLength;
		}

		#endregion

		#region k-nearest

		public int KNearest(in TVector point, int k, TValue[] results)
		{
			if (k <= 0 || root == NULL_NODE || results.Length == 0)
				return 0;

			k = Math.Min(k, results.Length);

			// Branch-and-bound with a simple binary max-heap of best-so-far.
			var bestValues = new TValue[k];
			var bestDistances = new float[k];
			int bestCount = 0;

			var stack = new Stack<int>(64);
			stack.Push(root);

			while (stack.Count > 0)
			{
				int nodeIndex = stack.Pop();
				ref Node node = ref nodes[nodeIndex];

				float distance = DistanceToBounds(point, node.Bounds);

				if (bestCount == k && distance >= bestDistances[0])
					continue; // heap root = worst of the best

				if (node.IsLeaf)
				{
					TValue value = leafValues[nodeIndex];

					float centerDistance = ops.DistanceSquared(ops.Center(tightBounds[value]), point);

					if (bestCount < k)
					{
						HeapPush(bestValues, bestDistances, ref bestCount, value, centerDistance, k);
					}
					else if (centerDistance < bestDistances[0])
					{
						bestValues[0] = value;
						bestDistances[0] = centerDistance;
						HeapifyDown(bestValues, bestDistances, bestCount);
					}
				}
				else
				{
					stack.Push(node.Child1);
					stack.Push(node.Child2);
				}
			}

			// Extract heap in increasing distance order.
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
			TValue[] values, float[] distances, ref int count, TValue value, float distance, int capacity)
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

		#region Tree maintenance

		/// <summary>Value stored per leaf node index (parallel to the node array).</summary>
		private TValue[] leafValues;

		private int AllocateNode()
		{
			if (leafValues == null || leafValues.Length != nodes.Length)
			{
				var newLeafValues = new TValue[nodes.Length];

				if (leafValues != null)
					Array.Copy(leafValues, newLeafValues, leafValues.Length);

				leafValues = newLeafValues;
			}

			if (freeList != NULL_NODE)
			{
				int index = freeList;
				freeList = nodes[index].Next;
				return index;
			}

			if (nodeCount == nodes.Length)
			{
				int newCapacity = nodes.Length * 2;

				Array.Resize(ref nodes, newCapacity);
				Array.Resize(ref leafValues, newCapacity);
			}

			return nodeCount++;
		}

		private void FreeNode(int index)
		{
			leafValues[index] = default;

			nodes[index] = default;
			nodes[index].Next = freeList;

			freeList = index;
		}

		private void InsertLeaf(int leaf)
		{
			if (root == NULL_NODE)
			{
				root = leaf;
				nodes[leaf].Parent = NULL_NODE;
				return;
			}

			// Stage 1: find the best sibling by surface-area heuristic (Box2D v3).
			TBounds leafBounds = nodes[leaf].Bounds;

			int index = root;

			while (!nodes[index].IsLeaf)
			{
				int child1 = nodes[index].Child1;
				int child2 = nodes[index].Child2;

				float area = ops.SurfaceMeasure(nodes[index].Bounds);

				TBounds combined = ops.Encapsulate(nodes[index].Bounds, leafBounds);
				float combinedArea = ops.SurfaceMeasure(combined);

				// Cost of creating a new parent here.
				float cost = 2f * combinedArea;

				// Minimum cost of pushing the leaf further down.
				float inheritanceCost = 2f * (combinedArea - area);

				float cost1 = DescendCost(child1, leafBounds, inheritanceCost);
				float cost2 = DescendCost(child2, leafBounds, inheritanceCost);

				if (cost < cost1 && cost < cost2)
					break;

				index = cost1 < cost2 ? child1 : child2;
			}

			// Stage 2: create a new parent for the sibling and the leaf.
			int sibling = index;
			int oldParent = nodes[sibling].Parent;

			int newParent = AllocateNode();

			nodes[newParent].Bounds = ops.Encapsulate(nodes[sibling].Bounds, leafBounds);
			nodes[newParent].IsLeaf = false;
			nodes[newParent].Height = nodes[sibling].Height + 1;
			nodes[newParent].Parent = oldParent;
			nodes[newParent].Child1 = sibling;
			nodes[newParent].Child2 = leaf;

			nodes[sibling].Parent = newParent;
			nodes[leaf].Parent = newParent;

			if (oldParent != NULL_NODE)
			{
				if (nodes[oldParent].Child1 == sibling)
					nodes[oldParent].Child1 = newParent;
				else
					nodes[oldParent].Child2 = newParent;
			}
			else
			{
				root = newParent;
			}

			// Stage 3: walk back up refitting bounds/heights and rotating for balance.
			int ancestor = nodes[leaf].Parent;

			while (ancestor != NULL_NODE)
			{
				ancestor = Balance(ancestor);

				int child1 = nodes[ancestor].Child1;
				int child2 = nodes[ancestor].Child2;

				nodes[ancestor].Height =
					1 + Math.Max(nodes[child1].Height, nodes[child2].Height);

				nodes[ancestor].Bounds = ops.Encapsulate(nodes[child1].Bounds, nodes[child2].Bounds);

				ancestor = nodes[ancestor].Parent;
			}
		}

		private float DescendCost(int childIndex, in TBounds leafBounds, float inheritanceCost)
		{
			TBounds combined = ops.Encapsulate(nodes[childIndex].Bounds, leafBounds);

			if (nodes[childIndex].IsLeaf)
				return ops.SurfaceMeasure(combined) + inheritanceCost;

			float oldArea = ops.SurfaceMeasure(nodes[childIndex].Bounds);
			float newArea = ops.SurfaceMeasure(combined);

			return (newArea - oldArea) + inheritanceCost;
		}

		private void RemoveLeaf(int leaf)
		{
			if (leaf == root)
			{
				root = NULL_NODE;
				return;
			}

			int parent = nodes[leaf].Parent;
			int grandParent = nodes[parent].Parent;

			int sibling = nodes[parent].Child1 == leaf
				? nodes[parent].Child2
				: nodes[parent].Child1;

			if (grandParent != NULL_NODE)
			{
				if (nodes[grandParent].Child1 == parent)
					nodes[grandParent].Child1 = sibling;
				else
					nodes[grandParent].Child2 = sibling;

				nodes[sibling].Parent = grandParent;

				FreeNode(parent);

				int ancestor = grandParent;

				while (ancestor != NULL_NODE)
				{
					ancestor = Balance(ancestor);

					int child1 = nodes[ancestor].Child1;
					int child2 = nodes[ancestor].Child2;

					nodes[ancestor].Bounds =
						ops.Encapsulate(nodes[child1].Bounds, nodes[child2].Bounds);

					nodes[ancestor].Height =
						1 + Math.Max(nodes[child1].Height, nodes[child2].Height);

					ancestor = nodes[ancestor].Parent;
				}
			}
			else
			{
				root = sibling;
				nodes[sibling].Parent = NULL_NODE;

				FreeNode(parent);
			}
		}

		/// <summary>
		/// AVL-style rotation pass (Box2D v3 Balance). Returns the node index that now
		/// occupies index's position in the tree.
		/// </summary>
		private int Balance(int iA)
		{
			if (nodes[iA].IsLeaf || nodes[iA].Height < 2)
				return iA;

			int iB = nodes[iA].Child1;
			int iC = nodes[iA].Child2;

			int balance = nodes[iC].Height - nodes[iB].Height;

			if (balance > 1)
				return RotateUp(iA, iC, iB);

			if (balance < -1)
				return RotateUp(iA, iB, iC);

			return iA;
		}

		/// <summary>
		/// Rotates the taller child iF up into iA's place (Box2D v3 Balance):
		/// iF takes iA's position and gets iA as a child; one of iF's grandchildren moves
		/// down to replace iF under iA, chosen by which union with iOther has the smaller
		/// surface measure.
		/// </summary>
		private int RotateUp(int iA, int iF, int iOther)
		{
			int iG1 = nodes[iF].Child1;
			int iG2 = nodes[iF].Child2;

			// iF takes iA's slot.
			nodes[iF].Parent = nodes[iA].Parent;
			nodes[iA].Parent = iF;
			nodes[iF].Child1 = iA;

			if (nodes[iF].Parent != NULL_NODE)
			{
				if (nodes[nodes[iF].Parent].Child1 == iA)
					nodes[nodes[iF].Parent].Child1 = iF;
				else
					nodes[nodes[iF].Parent].Child2 = iF;
			}
			else
			{
				root = iF;
			}

			// Choose which grandchild stays with iF and which moves down to iA.
			TBounds boundsOther = nodes[iOther].Bounds;

			float costG1 = ops.SurfaceMeasure(ops.Encapsulate(boundsOther, nodes[iG1].Bounds));
			float costG2 = ops.SurfaceMeasure(ops.Encapsulate(boundsOther, nodes[iG2].Bounds));

			if (costG1 < costG2)
			{
				// G1 pairs with iOther under iA; G2 stays under iF.
				nodes[iA].Child1 = iOther;
				nodes[iA].Child2 = iG1;
				nodes[iG1].Parent = iA;

				nodes[iF].Child2 = iG2;

				nodes[iA].Bounds = ops.Encapsulate(boundsOther, nodes[iG1].Bounds);
				nodes[iF].Bounds = ops.Encapsulate(nodes[iA].Bounds, nodes[iG2].Bounds);
			}
			else
			{
				// G2 pairs with iOther under iA; G1 stays under iF.
				nodes[iA].Child1 = iOther;
				nodes[iA].Child2 = iG2;
				nodes[iG2].Parent = iA;

				nodes[iF].Child2 = iG1;

				nodes[iA].Bounds = ops.Encapsulate(boundsOther, nodes[iG2].Bounds);
				nodes[iF].Bounds = ops.Encapsulate(nodes[iA].Bounds, nodes[iG1].Bounds);
			}

			nodes[iA].Height =
				1 + Math.Max(nodes[nodes[iA].Child1].Height, nodes[nodes[iA].Child2].Height);

			nodes[iF].Height =
				1 + Math.Max(nodes[nodes[iF].Child1].Height, nodes[nodes[iF].Child2].Height);

			return iF;
		}

		#endregion

		#region Guards

		private void ThrowIfQueryActive()
		{
			if (activeQueries > 0)
				throw new InvalidOperationException(
					"[DynamicBVH] Cannot modify the index during an active query");
		}

		private void ThrowIfModifiedDuringQuery(int startVersion)
		{
#if DEBUG
			if (version != startVersion)
				throw new InvalidOperationException(
					"[DynamicBVH] The index was modified during a query");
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
