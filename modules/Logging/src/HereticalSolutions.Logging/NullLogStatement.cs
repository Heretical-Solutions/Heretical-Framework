using System;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Singleton no-op log statement returned when logging is filtered at Prepare() time.
	/// All methods are no-ops. Zero allocation. The caller's expensive argument
	/// construction can be skipped by checking IsActive before building strings.
	/// </summary>
	public sealed class NullLogStatement
		: ILogStatement
	{
		public static readonly NullLogStatement Instance = new NullLogStatement();

		private NullLogStatement()
		{
		}

		#region ILogStatement

		public bool IsActive => false;

		public ILogStatement SetSeverity(
			ESeverity severity)
		{
			return this;
		}

		public ILogStatement SetSource(
			Type sourceType)
		{
			return this;
		}

		public ILogStatement SetSource<TSource>()
		{
			return this;
		}

		public ILogStatement SetSource(
			string sourceName)
		{
			return this;
		}

		public ILogStatement AddStackTrace()
		{
			return this;
		}

		public ILogStatement AddMetadata(
			string key,
			object value)
		{
			return this;
		}

		public void Log(
			string message)
		{
		}

		public void Log(
			string message,
			object[] arguments)
		{
		}

		public void LogWarning(
			string message)
		{
		}

		public void LogWarning(
			string message,
			object[] arguments)
		{
		}

		public void LogError(
			string message)
		{
		}

		public void LogError(
			string message,
			object[] arguments)
		{
		}

		public string FormatException(
			string message)
		{
			return message;
		}

		#endregion
	}
}
