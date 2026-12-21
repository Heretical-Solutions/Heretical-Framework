using HereticalSolutions.Persistence.Protobuf.Factories;

namespace HereticalSolutions.Persistence.Protobuf
{
	/// <summary>
	/// Builder extensions for the Protobuf format.
	/// </summary>
	public static class SerializerBuilderExtensionsProtobuf
	{
		/// <summary>Uses the Protobuf format for the command being built.</summary>
		public static ISerializationCommandBuilder ToProtobuf(
			this ISerializationCommandBuilder builder,
			ProtobufPersistenceFactory protobufPersistenceFactory)
		{
			return builder.ToFormat(
				() => protobufPersistenceFactory.BuildProtobufSerializer());
		}
	}
}
