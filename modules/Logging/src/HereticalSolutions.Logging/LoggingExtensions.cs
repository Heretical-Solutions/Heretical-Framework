using System;
using System.Diagnostics;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Extension methods for convenient logging patterns: log/warn/error with an
	/// optional source type, and exception formatting. All are null-safe on a
	/// null <see cref="ILogger"/>.
	/// </summary>
	public static class LoggingExtensions
	{
		#region Log with source

		public static void Log<TSource>(
			this ILogger logger,
			string message)
		{
			logger
				?.Prepare<TSource>()
					.Log(message);
		}

		public static void Log(
			this ILogger logger,
			Type logSource,
			string message)
		{
			logger
				?.Prepare(logSource)
					.Log(message);
		}

		#endregion

		#region Warning with source

		public static void LogWarning<TSource>(
			this ILogger logger,
			string message)
		{
			logger
				?.Prepare<TSource>(ESeverity.WARNING)
					.LogWarning(message);
		}

		public static void LogWarning(
			this ILogger logger,
			Type logSource,
			string message)
		{
			logger
				?.Prepare(
					logSource,
					ESeverity.WARNING)
					.LogWarning(message);
		}

		#endregion

		#region Error with source

		public static void LogError<TSource>(
			this ILogger logger,
			string message)
		{
			logger
				?.Prepare<TSource>(ESeverity.ERROR)
					.LogError(message);
		}

		public static void LogError(
			this ILogger logger,
			Type logSource,
			string message)
		{
			logger
				?.Prepare(
					logSource,
					ESeverity.ERROR)
					.LogError(message);
		}

		#endregion

		#region FormatException with source

		public static string FormatException<TSource>(
			this ILogger logger,
			string message)
		{
			if (logger == null)
			{
				return message;
			}

			return logger
				.Prepare<TSource>(ESeverity.ERROR)
				.FormatException(message);
		}

		public static string FormatException(
			this ILogger logger,
			Type logSource,
			string message)
		{
			if (logger == null)
			{
				return message;
			}

			return logger
				.Prepare(
					logSource,
					ESeverity.ERROR)
				.FormatException(message);
		}

		/// <summary>
		/// Attempts to format an exception message, auto-detecting the caller type
		/// from the stack trace. Falls back to the raw message if logger is null.
		/// </summary>
		/// <returns></returns>
		public static string TryFormatException(
			this ILogger logger,
			string message)
		{
			if (logger == null)
			{
				return message;
			}

			var stackTrace = new StackTrace();

			for (int i = 1; i < stackTrace.FrameCount; i++)
			{
				var frame = stackTrace.GetFrame(i);

				var declaringType = frame
					.GetMethod()
					.DeclaringType;

				if (declaringType != null
					&& declaringType != typeof(void)
					&& declaringType != typeof(LoggingExtensions))
				{
					return logger.FormatException(
						declaringType,
						message);
				}
			}

			return logger.FormatException(message);
		}

		public static string TryFormatException<TSource>(
			this ILogger logger,
			string message)
		{
			if (logger == null)
			{
				return message;
			}

			return logger.FormatException<TSource>(message);
		}

		public static string TryFormatException(
			this ILogger logger,
			Type logSource,
			string message)
		{
			if (logger == null)
			{
				return message;
			}

			return logger.FormatException(
				logSource,
				message);
		}

		#endregion

		#region Verbose / Debug / Fatal convenience

		public static void LogVerbose<TSource>(
			this ILogger logger,
			string message)
		{
			logger
				?.Prepare<TSource>(ESeverity.VERBOSE)
					.Log(message);
		}

		public static void LogVerbose(
			this ILogger logger,
			Type logSource,
			string message)
		{
			logger
				?.Prepare(
					logSource,
					ESeverity.VERBOSE)
					.Log(message);
		}

		public static void LogDebug<TSource>(
			this ILogger logger,
			string message)
		{
			logger
				?.Prepare<TSource>(ESeverity.DEBUG)
					.Log(message);
		}

		public static void LogDebug(
			this ILogger logger,
			Type logSource,
			string message)
		{
			logger
				?.Prepare(
					logSource,
					ESeverity.DEBUG)
					.Log(message);
		}

		public static void LogFatal<TSource>(
			this ILogger logger,
			string message)
		{
			logger
				?.Prepare<TSource>(ESeverity.FATAL)
					.LogError(message);
		}

		public static void LogFatal(
			this ILogger logger,
			Type logSource,
			string message)
		{
			logger
				?.Prepare(
					logSource,
					ESeverity.FATAL)
					.LogError(message);
		}

		#endregion
	}
}
