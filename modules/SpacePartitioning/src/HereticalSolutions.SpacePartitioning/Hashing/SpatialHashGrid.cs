using System;
using System.Collections.Generic;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Unbounded spatial hash grid (2D and 3D via the ops-witness pattern).
	/// Values are stored in every cell their bounds overlap; queries visit overlapped
	/// cells and dedup via a per-record stamp (no HashSet allocation).
	/// Buckets are pooled. Clear is O(touched cells).
	/// </summary>
	public class SpatialHashGrid<TValue, TBounds, TVector, TOps>
		: ISpatialIndex<TValue, TBounds, TVector>
		where TOps : struct, IBoundsOps<TBounds, TVector>
		where TBounds : struct
		where TVector : struct
	{
		private sealed class Record
		{
			public TValue Value;
			public TBounds Bounds;
			public int QueryStamp;
		}

		private sealed class Bucket
		{
			public List<Record> Records = new List<Record>(4);
		}

		private readonly TOps ops;
		private readonly float cellSize;
		private readonly Dictionary<long, Bucket> cells;
		private readonly Dictionary<TValue, Record> records;
		private readonly Stack<Bucket> bucketPool;

		private int queryStamp;
		private int version;
		private int activeQueries;

		public SpatialHashGrid(
			float cellSize,
			IEqualityComparer<TValue> comparer = null)
		{
			if (cellSize <= 0f)
				throw new ArgumentOutOfRangeException(nameof(cellSize));

			ops = new TOps();

			this.cellSize = cellSize;

			cells = new Dictionary<long, Bucket>();
			records = new Dictionary<TValue, Record>(comparer ?? EqualityComparer<TValue>.Default);
			bucketPool = new Stack<Bucket>();
		}

		public int Count => records.Count;

		#region ISpatialIndex

		public void Insert(TValue value, in TBounds bounds)
		{
			if (!TryInsert(value, bounds))
				throw new InvalidOperationException(
					$"[SpatialHashGrid] Value '{value}' is already registered");
		}

		public bool TryInsert(TValue value, in TBounds bounds)
		{
			ThrowIfQueryActive();

			if (records.ContainsKey(value))
				return false;

			var record = new Record { Value = value, Bounds = bounds };

			ForEachCellKey(bounds, key =>
			{
				if (!cells.TryGetValue(key, out var bucket))
				{
					bucket = bucketPool.Count > 0 ? bucketPool.Pop() : new Bucket();
					cells.Add(key, bucket);
				}

				bucket.Records.Add(record);
			});

			records.Add(value, record);

			version++;

			return true;
		}

		public bool Remove(TValue value)
		{
			ThrowIfQueryActive();

			if (!records.TryGetValue(value, out var record))
				return false;

			ForEachCellKey(record.Bounds, key =>
			{
				if (cells.TryGetValue(key, out var bucket))
				{
					bucket.Records.Remove(record);

					if (bucket.Records.Count == 0)
					{
						cells.Remove(key);
						bucketPool.Push(bucket);
					}
				}
			});

			records.Remove(value);

			version++;

			return true;
		}

		public bool Update(TValue value, in TBounds bounds)
		{
			ThrowIfQueryActive();

			if (!records.TryGetValue(value, out var record))
				return false;

			TBounds oldBounds = record.Bounds;

			record.Bounds = bounds;

			ForEachCellKey(oldBounds, key =>
			{
				if (!cells.TryGetValue(key, out var bucket))
					return;

				if (bucket.Records.Remove(record) && bucket.Records.Count == 0)
				{
					cells.Remove(key);
					bucketPool.Push(bucket);
				}
			});

			ForEachCellKey(bounds, key =>
			{
				if (!cells.TryGetValue(key, out var bucket))
				{
					bucket = bucketPool.Count > 0 ? bucketPool.Pop() : new Bucket();
					cells.Add(key, bucket);
				}

				if (!bucket.Records.Contains(record))
					bucket.Records.Add(record);
			});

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

			foreach (var pair in cells)
			{
				pair.Value.Records.Clear();
				bucketPool.Push(pair.Value);
			}

			cells.Clear();
			records.Clear();

			version++;
		}

		public void Query<TVisitor>(in TBounds area, ref TVisitor visitor)
			where TVisitor : ISpatialQueryVisitor<TValue, TBounds, TVector>
		{
			int startVersion = version;
			activeQueries++;

			if (queryStamp == int.MaxValue)
			{
				// The stamp space is exhausted: records may still hold stamps from a
				// previous cycle, and a wrapped stamp climbing back through those values
				// would collide with them and silently skip intersecting records. Clear
				// every stamp to the reserved never-stamped value and restart the cycle.
				foreach (var record in records.Values)
					record.QueryStamp = 0;

				queryStamp = 0;
			}

			queryStamp++;

			try
			{
				int x0 = CellIndex(ops.GetMin(area, 0));
				int x1 = CellIndex(ops.GetMax(area, 0));
				int y0 = CellIndex(ops.GetMin(area, 1));
				int y1 = CellIndex(ops.GetMax(area, 1));

				int z0 = 0;
				int z1 = 0;

				if (ops.Dimensions == 3)
				{
					z0 = CellIndex(ops.GetMin(area, 2));
					z1 = CellIndex(ops.GetMax(area, 2));
				}

				for (int z = z0; z <= z1; z++)
				for (int y = y0; y <= y1; y++)
				for (int x = x0; x <= x1; x++)
				{
					if (!cells.TryGetValue(PackKey(x, y, z), out var bucket))
						continue;

					for (int i = 0; i < bucket.Records.Count; i++)
					{
						var record = bucket.Records[i];

						if (record.QueryStamp == queryStamp)
							continue;

						record.QueryStamp = queryStamp;

						if (ops.Intersects(record.Bounds, area))
							if (!visitor.Visit(record.Value, record.Bounds))
								throw new EarlyOutException();
					}
				}
			}
			catch (EarlyOutException)
			{
				// visitor early-out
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

		#region Internals

		private delegate void CellKeyAction(long key);

		private void ForEachCellKey(in TBounds bounds, CellKeyAction action)
		{
			int dims = ops.Dimensions;

			int x0 = CellIndex(ops.GetMin(bounds, 0));
			int x1 = CellIndex(ops.GetMax(bounds, 0));
			int y0 = CellIndex(ops.GetMin(bounds, 1));
			int y1 = CellIndex(ops.GetMax(bounds, 1));

			if (dims == 2)
			{
				for (int x = x0; x <= x1; x++)
				for (int y = y0; y <= y1; y++)
					action(PackKey(x, y, 0));
			}
			else
			{
				int z0 = CellIndex(ops.GetMin(bounds, 2));
				int z1 = CellIndex(ops.GetMax(bounds, 2));

				for (int x = x0; x <= x1; x++)
				for (int y = y0; y <= y1; y++)
				for (int z = z0; z <= z1; z++)
					action(PackKey(x, y, z));
			}
		}

		private int CellIndex(float coordinate)
		{
			// Floor-division that handles negatives correctly.
			float scaled = coordinate / cellSize;
			return (int)Math.Floor(scaled);
		}

		private static long PackKey(int x, int y, int z)
		{
			// 21 bits per axis, offset to handle negatives without sign mangling.
			const long offset = (1L << 20);
			return ((x + offset) & 0x1FFFFFL)
				| (((y + offset) & 0x1FFFFFL) << 21)
				| (((z + offset) & 0x1FFFFFL) << 42);
		}

		private void ThrowIfQueryActive()
		{
			if (activeQueries > 0)
				throw new InvalidOperationException(
					"[SpatialHashGrid] Cannot modify the index during an active query");
		}

		private void ThrowIfModifiedDuringQuery(int startVersion)
		{
#if DEBUG
			if (version != startVersion)
				throw new InvalidOperationException(
					"[SpatialHashGrid] The index was modified during a query");
#endif
		}

		private sealed class EarlyOutException : Exception { }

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
	public class SpatialHashGrid2D<TValue>
		: SpatialHashGrid<TValue, AABB2, System.Numerics.Vector2, AABB2Ops>
	{
		public SpatialHashGrid2D(float cellSize) : base(cellSize) { }
	}

	/// <summary>3D facade.</summary>
	public class SpatialHashGrid3D<TValue>
		: SpatialHashGrid<TValue, AABB3, System.Numerics.Vector3, AABB3Ops>
	{
		public SpatialHashGrid3D(float cellSize) : base(cellSize) { }
	}
}
