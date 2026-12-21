using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// One queued streaming operation with its scoring context.
	/// </summary>
	public sealed class StreamingOp
	{
		/// <summary>Operation kind.</summary>
		public StreamingOpKind Kind;

		/// <summary>Baked descriptor of the target cell.</summary>
		public StreamingCellDescriptor Cell;

		/// <summary>Unsigned distance from the nearest anchor.</summary>
		public float DistanceToNearestAnchor;

		/// <summary>True when any anchor's volume sees the cell.</summary>
		public bool Visible;

		/// <summary>Consecutive passes the cell stayed in the desired set.</summary>
		public int ConsecutiveDesiredPasses;

		/// <summary>Cached policy score for this pass.</summary>
		public float Score;
	}

	/// <summary>
	/// Priority queue of streaming ops with coalescing (spec §3): one op per
	/// cell — re-enqueueing a pending cell replaces the op instead of
	/// duplicating it. Ordering is (score descending, cell id ordinal
	/// ascending) — the deterministic tie-break (decision R5).
	/// </summary>
	public sealed class StreamingQueue
	{
		private readonly List<StreamingOp> pending = new List<StreamingOp>();

		private readonly Dictionary<int, StreamingOp> byCellOrdinal =
			new Dictionary<int, StreamingOp>();

		private readonly ISchedulingPolicy policy;

		public StreamingQueue(ISchedulingPolicy policy)
		{
			this.policy = policy ?? new DefaultSchedulingPolicy();
		}

		/// <summary>Number of pending ops.</summary>
		public int Count => pending.Count;

		/// <summary>Pending ops in canonical execution order (score, then id ordinal).</summary>
		public IReadOnlyList<StreamingOp> Pending => pending;

		/// <summary>
		/// Enqueues an op, coalescing with any pending op for the same cell:
		/// the existing op is replaced and rescored.
		/// </summary>
		public void Enqueue(in StreamingOpInfo info)
		{
			float score = policy.Score(in info);

			if (byCellOrdinal.TryGetValue(info.Cell.Ordinal, out StreamingOp existing))
			{
				existing.Kind = info.Kind;
				existing.DistanceToNearestAnchor = info.DistanceToNearestAnchor;
				existing.Visible = info.Visible;
				existing.ConsecutiveDesiredPasses = info.ConsecutiveDesiredPasses;
				existing.Score = score;

				Sort();

				return;
			}

			var op = new StreamingOp
			{
				Kind = info.Kind,
				DistanceToNearestAnchor = info.DistanceToNearestAnchor,
				Visible = info.Visible,
				ConsecutiveDesiredPasses = info.ConsecutiveDesiredPasses,
				Score = score,
			};

			// Cell descriptor is resolved lazily by the scheduler via
			// IStreamingManifest.TryGet — the queue only carries the id.
			op.Cell = new StreamingCellDescriptor { Id = info.Cell };

			pending.Add(op);

			byCellOrdinal.Add(info.Cell.Ordinal, op);

			Sort();
		}

		/// <summary>True when an op for the cell is pending.</summary>
		public bool Contains(StreamingCellId cell)
		{
			return byCellOrdinal.ContainsKey(cell.Ordinal);
		}

		/// <summary>
		/// Removes the pending op for the cell, if any. Returns true when
		/// one was removed.
		/// </summary>
		public bool Remove(StreamingCellId cell)
		{
			if (!byCellOrdinal.TryGetValue(cell.Ordinal, out StreamingOp op))
				return false;

			byCellOrdinal.Remove(cell.Ordinal);

			pending.Remove(op);

			return true;
		}

		/// <summary>
		/// Removes and returns the highest-priority op, or null when empty.
		/// </summary>
		public StreamingOp Pop()
		{
			if (pending.Count == 0)
				return null;

			StreamingOp op = pending[pending.Count - 1];

			pending.RemoveAt(pending.Count - 1);

			byCellOrdinal.Remove(op.Cell.Id.Ordinal);

			return op;
		}

		/// <summary>Drops every pending op.</summary>
		public void Clear()
		{
			pending.Clear();
			byCellOrdinal.Clear();
		}

		private void Sort()
		{
			// Canonical order: ascending by (score desc, ordinal asc) — the
			// LAST element is the next to execute (Pop is O(1)).
			pending.Sort(Compare);
		}

		private static int Compare(StreamingOp a, StreamingOp b)
		{
			int byScore = a.Score.CompareTo(b.Score);

			if (byScore != 0)
				return byScore;

			return b.Cell.Id.Ordinal.CompareTo(a.Cell.Id.Ordinal);
		}
	}
}
