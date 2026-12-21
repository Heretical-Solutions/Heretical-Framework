using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Cheap always-on counters snapshot of the streaming pipeline (spec §8).
	/// </summary>
	public readonly struct StreamingCounters
	{
		/// <summary>Load ops started.</summary>
		public readonly long LoadsStarted;

		/// <summary>Load ops completed.</summary>
		public readonly long LoadsCompleted;

		/// <summary>Unload ops started.</summary>
		public readonly long UnloadsStarted;

		/// <summary>Unload ops completed.</summary>
		public readonly long UnloadsCompleted;

		/// <summary>Promote ops started.</summary>
		public readonly long PromotesStarted;

		/// <summary>Promote ops completed.</summary>
		public readonly long PromotesCompleted;

		/// <summary>Demote ops started.</summary>
		public readonly long DemotesStarted;

		/// <summary>Demote ops completed.</summary>
		public readonly long DemotesCompleted;

		/// <summary>In-flight ops cancelled.</summary>
		public readonly long Cancels;

		/// <summary>Loads that failed.</summary>
		public readonly long Failures;

		/// <summary>Memory-ceiling trips observed.</summary>
		public readonly long BudgetTrips;

		public StreamingCounters(
			long loadsStarted,
			long loadsCompleted,
			long unloadsStarted,
			long unloadsCompleted,
			long promotesStarted,
			long promotesCompleted,
			long demotesStarted,
			long demotesCompleted,
			long cancels,
			long failures,
			long budgetTrips)
		{
			LoadsStarted = loadsStarted;
			LoadsCompleted = loadsCompleted;
			UnloadsStarted = unloadsStarted;
			UnloadsCompleted = unloadsCompleted;
			PromotesStarted = promotesStarted;
			PromotesCompleted = promotesCompleted;
			DemotesStarted = demotesStarted;
			DemotesCompleted = demotesCompleted;
			Cancels = cancels;
			Failures = failures;
			BudgetTrips = budgetTrips;
		}
	}

	/// <summary>
	/// Gauges snapshot of the streaming pipeline (spec §8).
	/// </summary>
	public readonly struct StreamingGauges
	{
		/// <summary>Currently resident cells, per pyramid level.</summary>
		public readonly IReadOnlyList<int> ResidentCellsPerLevel;

		/// <summary>Currently in-flight ops.</summary>
		public readonly int InFlightOps;

		/// <summary>Pending queue depth.</summary>
		public readonly int QueueDepth;

		/// <summary>Current reserved bytes.</summary>
		public readonly long CurrentBytes;

		/// <summary>
		/// Estimate-vs-measured drift: (measured - estimated) summed over
		/// measured residencies, or 0 when nothing has been measured.
		/// </summary>
		public readonly long EstimateDriftBytes;

		public StreamingGauges(
			IReadOnlyList<int> residentCellsPerLevel,
			int inFlightOps,
			int queueDepth,
			long currentBytes,
			long estimateDriftBytes)
		{
			ResidentCellsPerLevel = residentCellsPerLevel;
			InFlightOps = inFlightOps;
			QueueDepth = queueDepth;
			CurrentBytes = currentBytes;
			EstimateDriftBytes = estimateDriftBytes;
		}
	}

	/// <summary>
	/// Per-pass stats snapshot (spec §8). Cheap, always on.
	/// </summary>
	public interface IStreamingStats
	{
		/// <summary>Cumulative counters.</summary>
		StreamingCounters Counters { get; }

		/// <summary>Current gauges.</summary>
		StreamingGauges Gauges { get; }
	}
}
