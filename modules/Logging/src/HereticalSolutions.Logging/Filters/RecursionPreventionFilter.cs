using System;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Prevents recursive logging by checking for a recursion marker prefix
	/// in the message during the post-enrichment ShouldEmit check.
	/// Also uses a thread-local guard to prevent re-entrant logging.
	/// </summary>
	public class RecursionPreventionFilter
		: ILogFilter
	{
		[ThreadStatic]
		private static bool isLogging;

		#region ILogFilter

		public bool ShouldLog(
			Type sourceType,
			ESeverity severity)
		{
			// If we're already inside a logging call on this thread, bail
			return !isLogging;
		}

		public bool ShouldEmit(
			ILogEntry entry)
		{
			if (entry.Message != null
				&& entry
					.Message
					.StartsWith(
					LoggingConstants.RecursionPreventionPrefix))
			{
				return false;
			}

			return true;
		}

		#endregion

		/// <summary>
		/// Call this to set the recursion guard before emitting to sinks.
		/// Must be paired with ExitGuard() in a try/finally.
		/// </summary>
		public static void EnterGuard()
		{
			isLogging = true;
		}

		public static void ExitGuard()
		{
			isLogging = false;
		}
	}
}
