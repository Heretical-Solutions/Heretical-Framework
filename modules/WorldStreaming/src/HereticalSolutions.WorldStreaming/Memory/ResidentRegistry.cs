using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Resident registry (spec §3 / Stage 6): the handle table of the
	/// streaming core. Tracks every cell in any state but Unloaded — its
	/// <see cref="StreamingCell"/> record, the last pass the cell was
	/// needed (LRU stamp backing eviction ordering, spec §4.6), and the
	/// scheduling priority of its last load.
	/// </summary>
	/// <remarks>
	/// Multi-cell assets (spec §2.1) are residency-refcounted per asset
	/// key by the loader; this registry refcounts at CELL granularity —
	/// exactly one entry per tracked cell, so loading the same cell twice
	/// through two paths is impossible by construction.
	/// </remarks>
	public sealed class ResidentRegistry
	{
		/// <summary>
		/// One tracked cell: runtime cell record plus LRU/priority stamps.
		/// </summary>
		public sealed class Entry
		{
			/// <summary>The runtime cell record (state machine + handle).</summary>
			public StreamingCell Cell;

			/// <summary>
			/// Pass index when the cell was last in the desired set (or was
			/// last touched by an HLOD transition) — the LRU stamp.
			/// </summary>
			public long LastNeededPass;

			/// <summary>
			/// Consecutive passes the cell stayed in the desired set
			/// (scheduling-policy continuity input).
			/// </summary>
			public int ConsecutiveDesiredPasses;

			/// <summary>Scheduling priority carried by the resident.</summary>
			public LoadPriority LastPriority;
		}

		private readonly Dictionary<int, Entry> entries =
			new Dictionary<int, Entry>();

		/// <summary>Number of tracked cells (any state but Unloaded).</summary>
		public int Count => entries.Count;

		/// <summary>Looks up the entry of a tracked cell.</summary>
		public bool TryGet(StreamingCellId id, out Entry entry)
		{
			return entries.TryGetValue(id.Ordinal, out entry);
		}

		/// <summary>
		/// Starts tracking a newly created cell. The cell must not be
		/// tracked already (one registry entry per resident cell).
		/// </summary>
		public Entry Register(StreamingCell cell, long currentPass)
		{
			var entry = new Entry
			{
				Cell = cell,
				LastNeededPass = currentPass,
				ConsecutiveDesiredPasses = 1,
				LastPriority = LoadPriority.Normal,
			};

			entries.Add(cell.Id.Ordinal, entry);

			return entry;
		}

		/// <summary>Stops tracking a cell (it has returned to Unloaded).</summary>
		public bool Remove(StreamingCellId id)
		{
			return entries.Remove(id.Ordinal);
		}

		/// <summary>
		/// Refreshes the LRU stamp: the cell was needed at
		/// <paramref name="currentPass"/>.
		/// </summary>
		public void StampNeeded(StreamingCellId id, long currentPass)
		{
			if (entries.TryGetValue(id.Ordinal, out Entry entry))
				entry.LastNeededPass = currentPass;
		}

		/// <summary>
		/// Appends the ids of every resident (presented) cell, in cell-id
		/// ordinal order (deterministic).
		/// </summary>
		public void GetResidents(List<StreamingCellId> destination)
		{
			foreach (KeyValuePair<int, Entry> pair in entries)
				if (pair.Value.Cell.State == CellState.Resident)
					destination.Add(pair.Value.Cell.Id);

			destination.Sort(CompareIds);
		}

		/// <summary>
		/// Appends the ordinals of every tracked cell (any state but
		/// Unloaded). Not cleared; appended to. Internal — transition
		/// bookkeeping.
		/// </summary>
		internal void FillTrackedOrdinals(List<int> destination)
		{
			foreach (KeyValuePair<int, Entry> pair in entries)
				destination.Add(pair.Key);
		}

		/// <summary>
		/// Fills <paramref name="levels"/> with the per-level resident-cell
		/// gauge (index = LOD level). Not cleared; indexes beyond the
		/// current pyramid depth stay untouched.
		/// </summary>
		internal void FillResidentCellsPerLevel(List<int> levels)
		{
			foreach (KeyValuePair<int, Entry> pair in entries)
			{
				Entry entry = pair.Value;

				if (entry.Cell.State != CellState.Resident)
					continue;

				int level = entry.Cell.Descriptor.LodLevel;

				while (levels.Count <= level)
					levels.Add(0);

				levels[level]++;
			}
		}

		/// <summary>
		/// Structural enumerator over the registry (allocation-free).
		/// </summary>
		public Dictionary<int, Entry>.Enumerator GetEnumerator()
		{
			return entries.GetEnumerator();
		}

		private static int CompareIds(StreamingCellId a, StreamingCellId b)
		{
			return a.Ordinal.CompareTo(b.Ordinal);
		}
	}
}
