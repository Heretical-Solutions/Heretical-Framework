using System;
using System.Collections.Generic;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Resolves an ILogger for a given source type.
	/// Checks per-type allow/deny rules and returns null if denied.
	/// When a type is denied at the resolver level, the caller gets null
	/// and can use null-conditional: logger.Log("msg") — zero overhead.
	/// </summary>
	public class LoggerResolver
		: ILoggerResolver
	{
		private readonly ILogger rootLogger;

		private readonly Dictionary<Type, bool> explicitLogSourceRules;

		private readonly bool allowedByDefault;

		/// <summary>
		/// Initializes a new instance of the <see cref="LoggerResolver"/> class.
		/// </summary>
		/// <param name="rootLogger"></param>
		/// <param name="explicitLogSourceRules"></param>
		/// <param name="allowedByDefault"></param>
		public LoggerResolver(
			ILogger rootLogger,
			Dictionary<Type, bool> explicitLogSourceRules,
			bool allowedByDefault)
		{
			this.rootLogger = rootLogger;

			this.explicitLogSourceRules = explicitLogSourceRules
				?? new Dictionary<Type, bool>();

			this.allowedByDefault = allowedByDefault;
		}

		#region ILoggerResolver

		public ILogger GetDefaultLogger()
		{
			return rootLogger;
		}

		public ILogger GetLogger<TLogSource>()
		{
			return GetLogger(typeof(TLogSource));
		}

		public ILogger GetLogger(
			Type logSourceType)
		{
			bool provide = allowedByDefault;

			if (logSourceType != null
				&& explicitLogSourceRules.TryGetValue(
					logSourceType,
					out var explicitRule))
			{
				provide = explicitRule;
			}

			if (provide)
			{
				return rootLogger;
			}

			return null;
		}

		#endregion
	}
}
