using HereticalSolutions.Persistence;
using HereticalSolutions.Persistence.Factories;

namespace HereticalSolutions.Logging.Factories
{
	/// <summary>
	/// Factory for logging persistence sinks: builds file sinks against the
	/// persistence stack.
	/// </summary>
	public class LoggerPersistenceFactory
	{
		#region Sinks

		/// <summary>
		/// Builds a <see cref="FileSink"/> against the persistence stack:
		/// Raw passthrough of a string into an append text file.
		/// </summary>
		public FileSink BuildFileSink(
			PersistenceFactory persistenceFactory,
			IPathSettings pathSettings)
		{
			var serializer = persistenceFactory.BuildSerializer();

			serializer
				.New()
				.ToRawObject()
				.AsTextFile()
				.WithPath(pathSettings.FullPath)
				.WithAppend()
				.Build(
					serializer);

			var result = new FileSink(
				serializer);

			return result;
		}

		#endregion
	}
}