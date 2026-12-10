using System;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Resolves an ILogger for a given source type.
	/// The resolver checks per-type settings (allowed/denied, minimum severity)
	/// and returns null if the source type is entirely denied.
	/// </summary>
	public interface ILoggerResolver
	{
		ILogger GetDefaultLogger();

		ILogger GetLogger<TLogSource>();

		ILogger GetLogger(
			Type logSourceType);
	}
}
