using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Cheap always-on stats snapshot over a <see cref="StreamingScheduler"/>
	/// (spec §8).
	/// </summary>
	public sealed class StreamingStats : IStreamingStats
	{
		private readonly StreamingScheduler scheduler;

		private readonly StreamingScheduler.MutableCounters counters;

		private readonly List<int> residentPerLevel = new List<int>();

		public StreamingStats(
			StreamingScheduler scheduler,
			StreamingScheduler.MutableCounters counters)
		{
			this.scheduler = scheduler;
			this.counters = counters ?? new StreamingScheduler.MutableCounters();
		}

		/// <summary>The mutable counters (scheduler writes, snapshot reads).</summary>
		public StreamingScheduler.MutableCounters Counters => counters;

		/// <inheritdoc/>
		StreamingCounters IStreamingStats.Counters => new StreamingCounters(
			counters.LoadsStarted,
			counters.LoadsCompleted,
			counters.UnloadsStarted,
			counters.UnloadsCompleted,
			counters.PromotesStarted,
			counters.PromotesCompleted,
			counters.DemotesStarted,
			counters.DemotesCompleted,
			counters.Cancels,
			counters.Failures,
			counters.BudgetTrips);

		/// <inheritdoc/>
		public StreamingGauges Gauges
		{
			get
			{
				residentPerLevel.Clear();

				scheduler.FillResidentCellsPerLevel(residentPerLevel);

				return new StreamingGauges(
					residentPerLevel.ToArray(),
					scheduler.InFlightCount,
					scheduler.QueueDepth,
					scheduler.TotalReservedBytes,
					scheduler.EstimateDriftBytes);
			}
		}
	}
}
