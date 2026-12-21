using System.Collections.Generic;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// One named metric entry a <see cref="IPass"/> recorded for the
	/// current frame (or for a completed track), consumed by the
	/// validation UI (architecture doc §7: per-pass live metrics).
	/// </summary>
	/// <remarks>
	/// Every entry carries a string <see cref="Label"/> and a numeric
	/// <see cref="Value"/> so both kinds of measurement survive the trip
	/// to the UI without a typed union.
	/// </remarks>
	public readonly struct PassMetric
	{
		/// <summary>Name of the pass that recorded the metric.</summary>
		public readonly string PassName;

		/// <summary>Metric label (e.g. <c>"head.Iterations"</c>).</summary>
		public readonly string Label;

		/// <summary>String payload (solver selections, warnings).</summary>
		public readonly string Text;

		/// <summary>Numeric payload (iteration counts, errors, flags).</summary>
		public readonly float Value;

		/// <summary>Creates a metric entry.</summary>
		public PassMetric(string passName, string label, string text, float value)
		{
			PassName = passName;
			Label = label;
			Text = text;
			Value = value;
		}
	}

	/// <summary>
	/// The per-run metric sink every pass may append into
	/// (<see cref="PassContext.Metrics"/>).
	/// </summary>
	/// <remarks>
	/// The list grows monotonically during a run; the consumer (validation
	/// UI, tests) clears it when it wants a fresh frame/track worth of
	/// data. Passes never remove entries.
	/// </remarks>
	public sealed class PassMetrics
	{
		private readonly List<PassMetric> _entries = new List<PassMetric>();

		/// <summary>All recorded entries, in append order.</summary>
		public IReadOnlyList<PassMetric> Entries
		{
			get => _entries;
		}

		/// <summary>Appends a numeric metric.</summary>
		public void Append(string passName, string label, float value)
		{
			_entries.Add(new PassMetric(passName, label, null, value));
		}

		/// <summary>Appends a string metric.</summary>
		public void Append(string passName, string label, string text)
		{
			_entries.Add(new PassMetric(passName, label, text, 0f));
		}

		/// <summary>Drops all recorded entries.</summary>
		public void Clear()
		{
			_entries.Clear();
		}
	}
}
