using System;
using System.Globalization;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Appends a timestamp to the log message during prefix-building phase.
	/// When entry.Message is empty (prefix accumulation), this appends:
	/// [HH:mm:ss.fff].
	/// </summary>
	public class TimestampEnricher
		: ILogEnricher
	{
		private readonly bool utc;

		/// <summary>
		/// Initializes a new instance of the <see cref="TimestampEnricher"/> class.
		/// </summary>
		/// <param name="utc"></param>
		public TimestampEnricher(
			bool utc = true)
		{
			this.utc = utc;
		}

		#region ILogEnricher

		public void Enrich(
			ILogEntry entry)
		{
			// Use the timestamp already set on the entry by the LogStatement,
			// falling back to DateTime.UtcNow/Now if it hasn't been set.
			DateTime timestamp = entry.Timestamp != default
				? entry.Timestamp
				: (utc
					? DateTime.UtcNow
					: DateTime.Now);

			entry.Message = string.Concat(
				entry.Message ?? string.Empty,
				"[",
				timestamp.ToString(
					"HH:mm:ss.fff",
					CultureInfo.InvariantCulture),
				"] ");
		}

		#endregion
	}
}
