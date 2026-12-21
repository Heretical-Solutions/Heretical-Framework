using System;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Composition factory for the WorldStreaming POCO core: builds the
	/// in-memory fake loader, counting adapter, memory governor, scheduler
	/// and diagnostics wired per the spec defaults.
	/// </summary>
	public static class WorldStreamingFactory
	{
		/// <summary>
		/// Creates a fully wired streaming core over a manifest with default
		/// policies, budgets, the in-memory fake loader and a
		/// <see cref="MemoryGovernor"/> whose ceiling is the manifest's total
		/// estimated cost.
		/// </summary>
		public static StreamingScheduler CreateDefault(
			IStreamingManifest manifest,
			out FakeCellContentLoader loader,
			out FakeAssetInstanceAdapter adapter,
			out MemoryGovernor memoryGovernor)
		{
			return CreateDefault(
				manifest,
				out loader,
				out adapter,
				out memoryGovernor,
				out _);
		}

		/// <summary>
		/// Creates a fully wired streaming core with its diagnostics pair:
		/// the cheap always-on <see cref="StreamingStats"/> snapshot and the
		/// dev-mode <see cref="StreamingIntegrityChecker"/> (spec §8). The
		/// checker shares the scheduler's live counters and observes the
		/// governor's reservations; run <see cref="IStreamingIntegrityChecker.AssertBalanced"/>
		/// per pass in dev builds and tests (any imbalance throws; in dev
		/// builds, log the report's fields loudly instead).
		/// </summary>
		public static StreamingScheduler CreateDefault(
			IStreamingManifest manifest,
			out FakeCellContentLoader loader,
			out FakeAssetInstanceAdapter adapter,
			out MemoryGovernor memoryGovernor,
			out StreamingIntegrityChecker integrityChecker)
		{
			if (manifest == null)
				throw new ArgumentNullException(nameof(manifest));

			loader = new FakeCellContentLoader();

			adapter = new FakeAssetInstanceAdapter();

			long ceiling = 0;

			foreach (StreamingCellDescriptor descriptor in manifest.All)
				ceiling += descriptor.EstimatedBytes;

			memoryGovernor = new MemoryGovernor(ceiling > 0 ? ceiling : long.MaxValue);

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				adapter,
				memoryGovernor: memoryGovernor);

			integrityChecker = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter,
				memoryGovernor);

			return scheduler;
		}
	}
}
