using System;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Filters out log entries below a global minimum severity.
	/// Checked at Prepare() time — if severity is below minimum,
	/// NullLogStatement is returned and no allocation happens.
	/// </summary>
	public class MinimumSeverityFilter
		: ILogFilter
	{
		private readonly ESeverity minimumSeverity;

		/// <summary>
		/// Initializes a new instance of the <see cref="MinimumSeverityFilter"/> class.
		/// </summary>
		/// <param name="minimumSeverity"></param>
		public MinimumSeverityFilter(
			ESeverity minimumSeverity)
		{
			this.minimumSeverity = minimumSeverity;
		}

		#region ILogFilter

		public bool ShouldLog(
			Type sourceType,
			ESeverity severity)
		{
			return severity >= minimumSeverity;
		}

		public bool ShouldEmit(
			ILogEntry entry)
		{
			return true;
		}

		#endregion
	}
}
