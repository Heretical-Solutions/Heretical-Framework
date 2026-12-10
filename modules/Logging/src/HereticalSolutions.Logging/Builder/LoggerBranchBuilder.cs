using System.Collections.Generic;

namespace HereticalSolutions.Logging.Builders
{
	/// <summary>
	/// Builder for a branch within the logging pipeline.
	/// Branches have their own enrichers and sinks but inherit
	/// the parent pipeline's filters.
	/// </summary>
	public class LoggerBranchBuilder
		: ILoggerBranchBuilder
	{
		private readonly List<ILogEnricher> enrichers = new List<ILogEnricher>();

		private readonly List<ILogSink> sinks = new List<ILogSink>();

		private bool threadSafe = false;

		#region ILoggerBranchBuilder

		public ILoggerBranchBuilder WithEnricher(
			ILogEnricher enricher)
		{
			if (enricher != null)
			{
				enrichers.Add(enricher);
			}

			return this;
		}

		public ILoggerBranchBuilder WithSink(
			ILogSink sink)
		{
			if (sink != null)
			{
				sinks.Add(sink);
			}

			return this;
		}

		public ILoggerBranchBuilder WithThreadSafety()
		{
			threadSafe = true;

			return this;
		}

		#endregion

		/// <summary>
		/// Builds the branch into a single ILogSink.
		/// If the branch has enrichers, wraps the sink(s) in SinkWithEnrichers.
		/// If thread safety is requested, wraps in SinkWithSemaphore.
		/// </summary>
		/// <returns></returns>
		public ILogSink BuildBranchSink()
		{
			ILogSink resultSink;

			if (sinks.Count == 0)
			{
				return null;
			}
			else if (sinks.Count == 1)
			{
				resultSink = sinks[0];
			}
			else
			{
				resultSink = new CompositeSink(sinks.ToArray());
			}

			if (threadSafe)
			{
				resultSink = new SinkWithSemaphore(resultSink);
			}

			if (enrichers.Count > 0)
			{
				resultSink = new SinkWithEnrichers(
					resultSink,
					enrichers.ToArray());
			}

			return resultSink;
		}
	}
}
