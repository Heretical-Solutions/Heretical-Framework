using HereticalSolutions.Logging;
using HereticalSolutions.Metadata;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence.Builders
{
	/// <summary>
	/// Mutable builder context: the command under construction plus the deferred
	/// build delegates (format/converter/medium are built lazily at Build() so
	/// path settings can be applied after the medium is chosen).
	/// </summary>
	public class SerializationCommandBuilderContext
	{
		/// <summary>The command under construction.</summary>
		public ISerializationCommand SerializationCommand;

		/// <summary>Deferred format build (runs at Build()).</summary>
		public System.Action DeferredBuildFormatSerializerDelegate;

		/// <summary>Deferred converter build (runs at Build()).</summary>
		public System.Action DeferredBuildDataConverterDelegate;

		/// <summary>Deferred medium build (runs at Build()).</summary>
		public System.Action DeferredBuildSerializationMediumDelegate;

		/// <summary>Optional logger.</summary>
		public ILogger Logger;

		/// <summary>Ensures the command has an arguments metadata instance.</summary>
		public void EnsureArgumentsExist()
		{
			if (SerializationCommand.Arguments == null)
			{
				SerializationCommand.Arguments = new MetadataBuilder().Build();
			}
		}
	}
}
