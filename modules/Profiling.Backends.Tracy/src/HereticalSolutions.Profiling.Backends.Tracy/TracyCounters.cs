using System;

namespace HereticalSolutions.Profiling.Backends.Tracy
{
	/// <summary>
	/// Named counter / gauge / plot helpers. Counters are the non-timing side
	/// of profiling: "entities processed", "bytes downloaded", "draw calls",
	/// "queue depth". They appear in Tracy's Plots view.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Each named counter is registered once (config emitted on first use) and
	/// then cheap to update. Values are emitted immediately; Tracy's client
	/// aggregates them per frame.
	/// </para>
	/// <para>
	/// Usage:
	/// <code>
	/// TracyCounters.Set("Gameplay/Entities", entityCount);
	/// TracyCounters.Add("Gameplay/Spawned", spawnedThisCall);
	/// TracyCounters.SetBytes("Streaming/Downloaded", bytes);
	/// TracyCounters.SetPercent("Gameplay/BudgetUsed", 42.0);
	/// </code>
	/// </para>
	/// </remarks>
	public static class TracyCounters
	{
		private static readonly object lockObject = new object();

		private static readonly System.Collections.Generic.HashSet<string> registered =
			new System.Collections.Generic.HashSet<string>();

		private static readonly System.Collections.Generic.Dictionary<string, double> accumulators =
			new System.Collections.Generic.Dictionary<string, double>();

		/// <summary>
		/// Registers a counter's display format. Called automatically by the
		/// <c>Set</c>/<c>Add</c> helpers; call it explicitly only to choose a
		/// format other than the default.
		/// </summary>
		public static void Register(
			string name,
			TracyNative.TracyPlotFormat format = TracyNative.TracyPlotFormat.Number,
			bool step = false,
			bool fill = true,
			uint color = 0)
		{
			if (string.IsNullOrEmpty(name))
				return;

			lock (lockObject)
			{
				if (registered.Contains(name))
					return;

				registered.Add(name);
			}

			TracyNative.PlotConfig(name, format, step, fill, color);
		}

		/// <summary>
		/// Sets a counter to an absolute value. Use for gauges (current queue
		/// depth, live entity count).
		/// </summary>
		public static void Set(
			string name,
			double value)
		{
			Register(name);

			TracyNative.Plot(name, value);
		}

		/// <summary>
		/// Sets an integer counter to an absolute value.
		/// </summary>
		public static void Set(
			string name,
			long value)
		{
			Register(name);

			TracyNative.Plot(name, value);
		}

		/// <summary>
		/// Sets a counter whose value is a byte count, so Tracy formats it with
		/// memory units.
		/// </summary>
		public static void SetBytes(
			string name,
			long bytes)
		{
			Register(name, TracyNative.TracyPlotFormat.Memory);

			TracyNative.Plot(name, bytes);
		}

		/// <summary>
		/// Sets a counter whose value is a percentage (0..100).
		/// </summary>
		public static void SetPercent(
			string name,
			double percent)
		{
			Register(name, TracyNative.TracyPlotFormat.Percentage);

			TracyNative.Plot(name, percent);
		}

		/// <summary>
		/// Adds to a named accumulator counter and emits the running total.
		/// Use for "per frame" tallies that are read once per frame.
		/// </summary>
		public static void Add(
			string name,
			double delta)
		{
			if (string.IsNullOrEmpty(name))
				return;

			double total;

			lock (lockObject)
			{
				accumulators.TryGetValue(name, out total);
				total += delta;
				accumulators[name] = total;
			}

			Register(name);

			TracyNative.Plot(name, total);
		}

		/// <summary>
		/// Resets a named accumulator to zero without emitting.
		/// </summary>
		public static void ResetAccumulator(
			string name)
		{
			lock (lockObject)
			{
				accumulators.Remove(name);
			}
		}

		/// <summary>
		/// Resets the registration cache. Call after the profiler reconnects if
		/// plot configuration needs to be re-sent.
		/// </summary>
		public static void ResetRegistrations()
		{
			lock (lockObject)
			{
				registered.Clear();
			}
		}
	}
}
