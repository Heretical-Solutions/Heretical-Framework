using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.Protobuf.Factories
{
	/// <summary>
	/// Factory for the Protobuf format serializer.
	/// </summary>
	public class ProtobufPersistenceFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public ProtobufPersistenceFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		/// <summary>Builds the Protobuf format serializer.</summary>
		public ProtobufSerializer BuildProtobufSerializer()
		{
			return new ProtobufSerializer(
				loggerResolver?.GetLogger<ProtobufSerializer>());
		}
	}
}
