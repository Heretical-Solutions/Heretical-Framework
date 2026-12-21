namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Runtime state of a streaming cell (spec §3).
	/// </summary>
	public enum CellState
	{
		/// <summary>Not loaded, no handle held.</summary>
		Unloaded = 0,

		/// <summary>A load op is queued but not started.</summary>
		Queued = 1,

		/// <summary>A load is in flight (handle issued, not yet ready).</summary>
		Loading = 2,

		/// <summary>Content loaded (handle ready), not yet presented.</summary>
		Loaded = 3,

		/// <summary>Instances are being presented (pooled rent in progress).</summary>
		Activating = 4,

		/// <summary>Content loaded and instances present.</summary>
		Resident = 5,

		/// <summary>Unload in progress (instances hidden, release pending).</summary>
		Evicting = 6,
	}
}
