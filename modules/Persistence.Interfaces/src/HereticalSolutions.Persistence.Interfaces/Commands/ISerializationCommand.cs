using HereticalSolutions.Metadata;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// A flat serialization command: the full configuration of one pipeline
	/// operation set. Each layer receives only what it needs via context structs
	/// (<see cref="FormatContext"/> for formats, <see cref="DataConversionContext"/>
	/// for converters) — the command itself is never passed downward.
	/// </summary>
	public interface ISerializationCommand
	{
		/// <summary>The root visitor driving type dispatch.</summary>
		ISerializationVisitor Visitor { get; set; }

		/// <summary>The format serializer (JSON, SeqBinary, Raw, …).</summary>
		IFormatSerializer FormatSerializer { get; set; }

		/// <summary>The data converter chain head; the default no-op converter when no transforms are added.</summary>
		IDataConverter DataConverter { get; set; }

		/// <summary>The storage medium.</summary>
		ISerializationMedium SerializationMedium { get; set; }

		/// <summary>Strongly-typed operation arguments (append, path, embedding, …).</summary>
		IMetadata Arguments { get; set; }
	}
}
