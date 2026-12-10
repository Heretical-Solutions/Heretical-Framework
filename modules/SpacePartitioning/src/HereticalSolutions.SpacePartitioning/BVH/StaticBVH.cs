using System;
using System.Collections.Generic;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Build-once static BVH with binned SAH construction and flat array layout
	/// (2D and 3D via the ops-witness pattern). No incremental updates: TryInsert,
	/// Remove and Update return false; rebuild via Build from the source set.
	/// Flat node array is cache-friendly and trivially serializable.
	/// </summary>
	public class StaticBVH<TValue, TBounds, TVector, TOps>
		: ISpatialIndex<TValue, TBounds, TVector>,
		  ISpatialRaycaster<TValue, TBounds, TVector>,
		  ISpatialKNearest<TValue, TBounds, TVector>
		where TOps : struct, IBoundsOps<TBounds, TVector>
		where TBounds : struct
		where TVector : struct
	{
		private const int BIN_COUNT = 16;

		public struct FlatNode
		{
			public TBounds Bounds;

			/// <summary>Interior: left child index. Leaf: start index into values.</summary>
			public int LeftOrValueStart;

			/// <summary>Interior: right child index. Leaf: value count (>0).</summary>
			public int RightOrValueCount;

			public bool IsLeaf => RightOrValueCount > 0;
		}

		private readonly TOps ops;

		private FlatNode[] nodes;
		private TValue[] values;
		private TBounds[] valueBounds;

		private int activeQueries;

		private StaticBVH()
		{
			ops = new TOps();
		}

		public int Count => values?.Length ?? 0;

		public FlatNode[] Nodes => nodes;
		public TValue[] Values => values;
		public TBounds[] ValueBounds => valueBounds;

		#region Build

		public static StaticBVH<TValue, TBounds, TVector, TOps> Build(
			IReadOnlyList<TValue> buildValues,
			IReadOnlyList<TBounds> buildBounds,
			int maxLeafSize = 4)
		{
			if (buildValues == null || buildBounds == null || buildValues.Count != buildBounds.Count)
				throw new ArgumentException("[StaticBVH] values and bounds must be non-null and equal length");

			var result = new StaticBVH<TValue, TBounds, TVector, TOps>();

			int n = buildValues.Count;

			result.values = new TValue[n];
			result.valueBounds = new TBounds[n];

			if (n == 0)
			{
				result.nodes = new FlatNode[0];
				return result;
			}

			var seen = new HashSet<TValue>();

			foreach (var v in buildValues)
				if (!seen.Add(v))
					throw new InvalidOperationException($"[StaticBVH] Duplicate value '{v}' in build set");

			var orderedValues = new List<TValue>(buildValues);
			var orderedBounds = new List<TBounds>(buildBounds);

			var nodeList = new List<FlatNode>(Math.Max(1, 2 * n - 1));

			result.BuildRecursive(
				nodeList, orderedValues, orderedBounds, 0, n, Math.Max(1, maxLeafSize));

			result.nodes = nodeList.ToArray();
			result.values = orderedValues.ToArray();
			result.valueBounds = orderedBounds.ToArray();

			return result;
		}

		private int BuildRecursive(
			List<FlatNode> nodeList,
			List<TValue> orderedValues,
			List<TBounds> orderedBounds,
			int start,
			int count,
			int maxLeafSize)
		{
			TBounds union = orderedBounds[start];

			for (int i = start + 1; i < start + count; i++)
				union = ops.Encapsulate(union, orderedBounds[i]);

			int nodeIndex = nodeList.Count;

			nodeList.Add(default(FlatNode)); // placeholder, patched below

			if (count <= maxLeafSize)
			{
				nodeList[nodeIndex] = new FlatNode
				{
					Bounds = union,
					LeftOrValueStart = start,
					RightOrValueCount = count
				};

				return nodeIndex;
			}

			int axis = ops.LongestAxis(union);

			// Centroid extent along the split axis.
			float axisMin = float.MaxValue;
			float axisMax = float.MinValue;

			for (int i = start; i < start + count; i++)
			{
				float center = ops.GetComponent(ops.Center(orderedBounds[i]), axis);

				if (center < axisMin) axisMin = center;
				if (center > axisMax) axisMax = center;
			}

			float extent = axisMax - axisMin;

			if (extent < 1e-6f)
			{
				nodeList[nodeIndex] = new FlatNode
				{
					Bounds = union,
					LeftOrValueStart = start,
					RightOrValueCount = count
				};

				return nodeIndex;
			}

			// Bin by centroid.
			var binCounts = new int[BIN_COUNT];
			var binBounds = new TBounds[BIN_COUNT];
			var binAny = new bool[BIN_COUNT];

			for (int i = start; i < start + count; i++)
			{
				int bin = BinIndex(ops.GetComponent(ops.Center(orderedBounds[i]), axis), axisMin, extent);

				binCounts[bin]++;
				binBounds[bin] = binAny[bin]
					? ops.Encapsulate(binBounds[bin], orderedBounds[i])
					: orderedBounds[i];
				binAny[bin] = true;
			}

			// SAH cost per split plane.
			float bestCost = float.MaxValue;
			int bestSplit = -1;

			for (int split = 1; split < BIN_COUNT; split++)
			{
				int leftCount = 0;
				int rightCount = 0;

				TBounds leftBounds = default;
				TBounds rightBounds = default;

				bool leftAny = false;
				bool rightAny = false;

				for (int b = 0; b < split; b++)
				{
					if (!binAny[b]) continue;

					leftCount += binCounts[b];
					leftBounds = leftAny ? ops.Encapsulate(leftBounds, binBounds[b]) : binBounds[b];
					leftAny = true;
				}

				for (int b = split; b < BIN_COUNT; b++)
				{
					if (!binAny[b]) continue;

					rightCount += binCounts[b];
					rightBounds = rightAny ? ops.Encapsulate(rightBounds, binBounds[b]) : binBounds[b];
					rightAny = true;
				}

				if (leftCount == 0 || rightCount == 0)
					continue;

				float cost =
					ops.SurfaceMeasure(leftBounds) * leftCount
					+ ops.SurfaceMeasure(rightBounds) * rightCount;

				if (cost < bestCost)
				{
					bestCost = cost;
					bestSplit = split;
				}
			}

			if (bestSplit < 0)
			{
				nodeList[nodeIndex] = new FlatNode
				{
					Bounds = union,
					LeftOrValueStart = start,
					RightOrValueCount = count
				};

				return nodeIndex;
			}

			// Hoare-style in-place partition by bin side.
			int leftEdge = start;
			int rightEdge = start + count - 1;

			while (leftEdge <= rightEdge)
			{
				int bin = BinIndex(
					ops.GetComponent(ops.Center(orderedBounds[leftEdge]), axis), axisMin, extent);

				if (bin < bestSplit)
				{
					leftEdge++;
				}
				else
				{
					(orderedBounds[leftEdge], orderedBounds[rightEdge]) =
						(orderedBounds[rightEdge], orderedBounds[leftEdge]);

					(orderedValues[leftEdge], orderedValues[rightEdge]) =
						(orderedValues[rightEdge], orderedValues[leftEdge]);

					rightEdge--;
				}
			}

			int leftPartition = leftEdge - start;

			if (leftPartition == 0 || leftPartition == count)
			{
				nodeList[nodeIndex] = new FlatNode
				{
					Bounds = union,
					LeftOrValueStart = start,
					RightOrValueCount = count
				};

				return nodeIndex;
			}

			int leftIndex = BuildRecursive(
				nodeList, orderedValues, orderedBounds, start, leftPartition, maxLeafSize);

			int rightIndex = BuildRecursive(
				nodeList, orderedValues, orderedBounds,
				start + leftPartition, count - leftPartition, maxLeafSize);

			nodeList[nodeIndex] = new FlatNode
			{
				Bounds = union,
				LeftOrValueStart = leftIndex,
				RightOrValueCount = -rightIndex // negative => interior, right = -field
			};

			return nodeIndex;
		}

		private static int BinIndex(float center, float axisMin, float extent)
		{
			int bin = (int)((center - axisMin) / extent * (BIN_COUNT - 1));

			if (bin < 0) return 0;
			if (bin >= BIN_COUNT) return BIN_COUNT - 1;

			return bin;
		}

		#endregion

		#region Queries

		public void Query<TVisitor>(in TBounds area, ref TVisitor visitor)
			where TVisitor : ISpatialQueryVisitor<TValue, TBounds, TVector>
		{
			if (nodes.Length == 0)
				return;

			activeQueries++;

			try
			{
				var stack = new Stack<int>(64);
				stack.Push(0);

				while (stack.Count > 0)
				{
					ref FlatNode node = ref nodes[stack.Pop()];

					if (!ops.Intersects(node.Bounds, area))
						continue;

					if (node.IsLeaf)
					{
						for (int i = node.LeftOrValueStart;
							i < node.LeftOrValueStart + node.RightOrValueCount;
							i++)
						{
							if (ops.Intersects(valueBounds[i], area)
								&& !visitor.Visit(values[i], valueBounds[i]))
								return;
						}
					}
					else
					{
						stack.Push(node.LeftOrValueStart);
						stack.Push(-node.RightOrValueCount);
					}
				}
			}
			finally
			{
				activeQueries--;
			}
		}

		public int Query(in TBounds area, TValue[] results)
		{
			var bufferVisitor = new BufferVisitor { Results = results, Written = 0 };

			Query(area, ref bufferVisitor);

			return bufferVisitor.Written;
		}

		public void Raycast<TVisitor>(
			in TVector origin,
			in TVector direction,
			float maxLength,
			ref TVisitor visitor)
			where TVisitor : ISpatialRaycastVisitor<TValue, TBounds, TVector>
		{
			if (nodes.Length == 0)
				return;

			activeQueries++;

			try
			{
				var stack = new Stack<int>(64);
				stack.Push(0);

				while (stack.Count > 0)
				{
					ref FlatNode node = ref nodes[stack.Pop()];

					if (!ops.RayIntersect(node.Bounds, origin, direction, out float nodeT)
						|| nodeT > maxLength)
						continue;

					if (node.IsLeaf)
					{
						for (int i = node.LeftOrValueStart;
							i < node.LeftOrValueStart + node.RightOrValueCount;
							i++)
						{
							if (ops.RayIntersect(valueBounds[i], origin, direction, out float t)
								&& t <= maxLength
								&& !visitor.Visit(values[i], valueBounds[i], t))
								return;
						}
					}
					else
					{
						stack.Push(node.LeftOrValueStart);
						stack.Push(-node.RightOrValueCount);
					}
				}
			}
			finally
			{
				activeQueries--;
			}
		}

		public int KNearest(in TVector point, int k, TValue[] results)
		{
			if (k <= 0 || nodes.Length == 0 || results.Length == 0)
				return 0;

			k = Math.Min(k, results.Length);

			var bestValues = new TValue[k];
			var bestDistances = new float[k];
			int bestCount = 0;

			var stack = new Stack<int>(64);
			stack.Push(0);

			while (stack.Count > 0)
			{
				ref FlatNode node = ref nodes[stack.Pop()];

				float nodeDistance = DistanceToBounds(point, node.Bounds);

				if (bestCount == k && nodeDistance >= bestDistances[0])
					continue;

				if (node.IsLeaf)
				{
					for (int i = node.LeftOrValueStart;
						i < node.LeftOrValueStart + node.RightOrValueCount;
						i++)
					{
						float distance = ops.DistanceSquared(ops.Center(valueBounds[i]), point);

						if (bestCount < k)
						{
							HeapPush(bestValues, bestDistances, ref bestCount, values[i], distance);
						}
						else if (distance < bestDistances[0])
						{
							bestValues[0] = values[i];
							bestDistances[0] = distance;
							HeapifyDown(bestValues, bestDistances, bestCount);
						}
					}
				}
				else
				{
					stack.Push(node.LeftOrValueStart);
					stack.Push(-node.RightOrValueCount);
				}
			}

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

		#endregion

		#region ISpatialIndex (mutations rejected — static structure)

		public void Insert(TValue value, in TBounds bounds)
			=> throw new NotSupportedException("[StaticBVH] is build-once; rebuild instead");

		public bool TryInsert(TValue value, in TBounds bounds) => false;

		public bool Remove(TValue value) => false;

		public bool Update(TValue value, in TBounds bounds) => false;

		public bool TryGetBounds(TValue value, out TBounds bounds)
		{
			if (values != null)
			{
				for (int i = 0; i < values.Length; i++)
				{
					if (EqualityComparer<TValue>.Default.Equals(values[i], value))
					{
						bounds = valueBounds[i];
						return true;
					}
				}
			}

			bounds = default;
			return false;
		}

		public bool Contains(TValue value) => TryGetBounds(value, out _);

		public void Clear()
		{
			if (activeQueries > 0)
				throw new InvalidOperationException(
					"[StaticBVH] Cannot clear during an active query");

			nodes = new FlatNode[0];
			values = new TValue[0];
			valueBounds = new TBounds[0];
		}

		#endregion

		#region Internals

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
