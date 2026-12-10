using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Builds the format, medium, converter, and visitor infrastructure a
	/// serialization command needs. The command builder consumes this contract
	/// so the core implementation package is not referenced by the contracts.
	/// </summary>
	public interface ISerializationCommandFactory
	{
		/// <summary>Builds the raw pass-through format serializer.</summary>
		IFormatSerializer BuildRawObjectSerializer();

		/// <summary>Builds the sequential binary format serializer.</summary>
		IFormatSerializer BuildSequentialBinaryFormatSerializer();

		/// <summary>Builds a memory stream medium.</summary>
		ISerializationMedium BuildMemoryStreamMedium();

		/// <summary>Builds a cached string medium.</summary>
		ISerializationMedium BuildCachedStringMedium();

		/// <summary>Builds a cached byte[] medium.</summary>
		ISerializationMedium BuildCachedBytesMedium();

		/// <summary>Builds a text file medium at the given path.</summary>
		ISerializationMedium BuildTextFileMedium(
			string fullPath);

		/// <summary>Builds a binary file medium at the given path.</summary>
		ISerializationMedium BuildBinaryFileMedium(
			string fullPath);

		/// <summary>Builds a string medium backed by the given getter and setter.</summary>
		ISerializationMedium BuildStringMedium(
			Func<string> valueGetter,
			Action<string> valueSetter);

		/// <summary>Builds the default data converter.</summary>
		IDataConverter BuildMediumFacade();

		/// <summary>Builds the root serialization visitor chain.</summary>
		ISerializationVisitor BuildRootSerializerVisitor();
	}
}
