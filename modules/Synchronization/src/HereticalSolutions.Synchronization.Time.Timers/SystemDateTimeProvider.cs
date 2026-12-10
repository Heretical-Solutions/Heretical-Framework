using System;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// <see cref="IDateTimeProvider"/> backed by the system clock (UTC).
	/// </summary>
	public sealed class SystemDateTimeProvider
		: IDateTimeProvider
	{
		public static readonly SystemDateTimeProvider Instance =
			new SystemDateTimeProvider();

		private SystemDateTimeProvider()
		{
		}

		public DateTime UtcNow => DateTime.UtcNow;
	}
}
