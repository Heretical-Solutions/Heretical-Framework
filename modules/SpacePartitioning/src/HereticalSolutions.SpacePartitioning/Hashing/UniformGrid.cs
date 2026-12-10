using System;
using System.Collections.Generic;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Bounded dense uniform grid (2D and 3D via the ops-witness pattern).
	/// Flat cell array + pooled per-cell lists. Clear is O(dirty cells) via a guarded
	/// dirty list (no silent drops, boundary-inclusive,
	/// no dirty-list overflow).
	/// </summary>
	public class UniformGrid<TValue, TBounds, TVector, TOps>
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

		private readonly TOps ops;
		private readonly TBounds extent;
		private readonly float cellSize;

		private readonly int cellsPerAxis0;
		private readonly int cellsPerAxis1;
		private readonly int cellsPerAxis2; // 1 in 2D

		private List<Record>[] cellLists;
		private readonly Stack<List<Record>> listPool;

		/// <summary>Indices of cells currently holding records (guarded dirty list).</summary>
		private readonly List<int> dirtyCells;

		private readonly Dictionary<TValue, Record> records;

		private int queryStamp;
		private int version;
		private int activeQueries;

		public UniformGrid(
			in TBounds extent,
			float cellSize,
			IEqualityComparer<TValue> comparer = null)
		{
			if (cellSize <= 0f)
				throw new ArgumentOutOfRangeException(nameof(cellSize));

			ops = new TOps();

			this.extent = extent;
			this.cellSize = cellSize;

			cellsPerAxis0 = Math.Max(1, (int)Math.Ceiling(
				(ops.GetMax(extent, 0) - ops.GetMin(extent, 0)) / cellSize));
			cellsPerAxis1 = Math.Max(1, (int)Math.Ceiling(
				(ops.GetMax(extent, 1) - ops.GetMin(extent, 1)) / cellSize));
			cellsPerAxis2 = ops.Dimensions == 3
				? Math.Max(1, (int)Math.Ceiling((ops.GetMax(extent, 2) - ops.GetMin(extent, 2)) / cellSize))
				: 1;

			cellLists = new List<Record>[cellsPerAxis0 * cellsPerAxis1 * cellsPerAxis2];
			listPool = new Stack<List<Record>>();
			dirtyCells = new List<int>();

			records = new Dictionary<TValue, Record>(comparer ?? EqualityComparer<TValue>.Default);
		}

		public int Count => records.Count;

		#region ISpatialIndex

		public void Insert(TValue value, in TBounds bounds)
		{
			if (!TryInsert(value, bounds))
				throw new InvalidOperationException(
					$"[UniformGrid] Value '{value}' is already registered");
		}

		public bool TryInsert(TValue value, in TBounds bounds)
		{
			ThrowIfQueryActive();

			if (records.ContainsKey(value))
				return false;

			// Out-of-extent values are rejected, not silently dropped (legacy S3).
			if (!ops.Intersects(extent, bounds))
				return false;

			var record = new Record { Value = value, Bounds = bounds };

			ForEachCellIndex(bounds, index =>
			{
				var list = cellLists[index];

				if (list == null)
				{
					list = listPool.Count > 0 ? listPool.Pop() : new List<Record>(4);
					cellLists[index] = list;
					dirtyCells.Add(index);
				}

				list.Add(record);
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

			ForEachCellIndex(record.Bounds, index =>
			{
				cellLists[index]?.Remove(record);
			});

			records.Remove(value);

			version++;

			return true;
		}

		public bool Update(TValue value, in TBounds bounds)
		{
			ThrowIfQueryActive();

			if (!records.ContainsKey(value))
				return false;

			if (!ops.Intersects(extent, bounds))
				return false;

			Remove(value);
			TryInsert(value, bounds);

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

		/// <summary>
		/// O(dirty cells) clear — the intended fast path for per-frame transient data.
		/// </summary>
		public void Clear()
		{
			ThrowIfQueryActive();

			for (int i = 0; i < dirtyCells.Count; i++)
			{
				int index = dirtyCells[i];
				var list = cellLists[index];

				if (list != null)
				{
					list.Clear();
					listPool.Push(list);
					cellLists[index] = null;
				}
			}

			dirtyCells.Clear();
			records.Clear();

			version++;
		}

		public void Query<TVisitor>(in TBounds area, ref TVisitor visitor)
			where TVisitor : ISpatialQueryVisitor<TValue, TBounds, TVector>
		{
			if (!ops.Intersects(extent, area))
				return;

			int startVersion = version;
			activeQueries++;
			queryStamp++;

			try
			{
				int x0 = ClampCell(ops.GetMin(area, 0), cellsPerAxis0, 0);
				int x1 = ClampCell(ops.GetMax(area, 0), cellsPerAxis0, 0);
				int y0 = ClampCell(ops.GetMin(area, 1), cellsPerAxis1, 1);
				int y1 = ClampCell(ops.GetMax(area, 1), cellsPerAxis1, 1);

				int z0 = 0;
				int z1 = 0;

				if (ops.Dimensions == 3)
				{
					z0 = ClampCell(ops.GetMin(area, 2), cellsPerAxis2, 2);
					z1 = ClampCell(ops.GetMax(area, 2), cellsPerAxis2, 2);
				}

				for (int z = z0; z <= z1; z++)
				for (int y = y0; y <= y1; y++)
				for (int x = x0; x <= x1; x++)
				{
					int index = x + y * cellsPerAxis0 + z * cellsPerAxis0 * cellsPerAxis1;

					var list = cellLists[index];

					if (list == null)
						continue;

					for (int i = 0; i < list.Count; i++)
					{
						var record = list[i];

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

		private delegate void CellIndexAction(int index);

		/// <summary>
		/// Iterates indices of cells overlapped by the bounds, clamped to the extent.
		/// Cell mapping is boundary-inclusive: a max exactly on a cell boundary also
		/// maps into the next cell (consistent for insert and query — superset is
		/// filtered by exact bounds intersection at visit time).
		/// </summary>
		private void ForEachCellIndex(in TBounds bounds, CellIndexAction action)
		{
			int x0 = ClampCell(ops.GetMin(bounds, 0), cellsPerAxis0, 0);
			int x1 = ClampCell(ops.GetMax(bounds, 0), cellsPerAxis0, 0);
			int y0 = ClampCell(ops.GetMin(bounds, 1), cellsPerAxis1, 1);
			int y1 = ClampCell(ops.GetMax(bounds, 1), cellsPerAxis1, 1);

			if (ops.Dimensions == 2)
			{
				for (int x = x0; x <= x1; x++)
				for (int y = y0; y <= y1; y++)
					action(x + y * cellsPerAxis0);
			}
			else
			{
				int z0 = ClampCell(ops.GetMin(bounds, 2), cellsPerAxis2, 2);
				int z1 = ClampCell(ops.GetMax(bounds, 2), cellsPerAxis2, 2);

				for (int x = x0; x <= x1; x++)
				for (int y = y0; y <= y1; y++)
				for (int z = z0; z <= z1; z++)
					action(x + y * cellsPerAxis0 + z * cellsPerAxis0 * cellsPerAxis1);
			}
		}

		private int ClampCell(float coordinate, int cellsInAxis, int axis)
		{
			float origin = ops.GetMin(extent, axis);

			int cell = (int)Math.Floor((coordinate - origin) / cellSize);

			if (cell < 0)
				cell = 0;
			else if (cell >= cellsInAxis)
				cell = cellsInAxis - 1;

			return cell;
		}

		private void ThrowIfQueryActive()
		{
			if (activeQueries > 0)
				throw new InvalidOperationException(
					"[UniformGrid] Cannot modify the index during an active query");
		}

		private void ThrowIfModifiedDuringQuery(int startVersion)
		{
#if DEBUG
			if (version != startVersion)
				throw new InvalidOperationException(
					"[UniformGrid] The index was modified during a query");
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
	public class UniformGrid2D<TValue>
		: UniformGrid<TValue, AABB2, System.Numerics.Vector2, AABB2Ops>
	{
		public UniformGrid2D(in AABB2 extent, float cellSize) : base(extent, cellSize) { }
	}

	/// <summary>3D facade.</summary>
	public class UniformGrid3D<TValue>
		: UniformGrid<TValue, AABB3, System.Numerics.Vector3, AABB3Ops>
	{
		public UniformGrid3D(in AABB3 extent, float cellSize) : base(extent, cellSize) { }
	}
}
