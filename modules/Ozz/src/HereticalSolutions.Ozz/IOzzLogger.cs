namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Minimal logger surface for the Ozz runtime. Decoupled from the
	/// project's full <c>HereticalSolutions.Logging.ILogger</c> so this
	/// assembly does not need to reference <c>Core</c>. The Unity layer
	/// adapts an <c>ILogger</c> to this via a Unity-layer logger adapter.
	/// </summary>
	public interface IOzzLogger
	{
		void Log(string message);

		void LogWarning(string message);

		void LogError(string message);
	}

	/// <summary>
	/// No-op logger used when no logger is supplied. All calls are elided.
	/// </summary>
	public sealed class NullOzzLogger : IOzzLogger
	{
		public static readonly NullOzzLogger Instance = new NullOzzLogger();

		public void Log(string message) { }

		public void LogWarning(string message) { }

		public void LogError(string message) { }
	}
}
