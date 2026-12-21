namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Result of a loader handle-normalization sanity check (EditMode-testable
	/// logic, engine-free).
	/// </summary>
	public readonly struct LoaderNormalizationReport
	{
		/// <summary>BeginLoad calls observed.</summary>
		public readonly int BeginLoadCalls;

		/// <summary>Cancel calls observed.</summary>
		public readonly int CancelCalls;

		/// <summary>Release calls observed.</summary>
		public readonly int ReleaseCalls;

		/// <summary>Handles that reached Ready.</summary>
		public readonly int Completions;

		/// <summary>Handles that failed.</summary>
		public readonly int Failures;

		/// <summary>Asset keys currently held.</summary>
		public readonly int LiveAssetCount;

		public LoaderNormalizationReport(
			int beginLoadCalls,
			int cancelCalls,
			int releaseCalls,
			int completions,
			int failures,
			int liveAssetCount)
		{
			BeginLoadCalls = beginLoadCalls;
			CancelCalls = cancelCalls;
			ReleaseCalls = releaseCalls;
			Completions = completions;
			Failures = failures;
			LiveAssetCount = liveAssetCount;
		}

		/// <summary>
		/// True when no asset key is still held (every completed/failed
		/// load's leases were released and every multi-cell slot drained).
		/// </summary>
		public bool IsDrained => LiveAssetCount == 0;
	}
}
