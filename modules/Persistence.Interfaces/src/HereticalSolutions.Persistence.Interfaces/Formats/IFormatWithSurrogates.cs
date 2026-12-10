using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// A format that maps DTO types to surrogate types for serialization
	/// (e.g. XML needs XmlSerializer-friendly types with string-serialized
	/// members; Protobuf needs attributed types). Mapping code lives in the
	/// format module, not the visitor.
	/// </summary>
	public interface IFormatWithSurrogates
	{
		/// <summary>Whether the given DTO type has a registered surrogate.</summary>
		bool TryGetSurrogateType(
			Type dtoType,
			out Type surrogateType);

		/// <summary>Maps a DTO instance to its surrogate instance.</summary>
		bool TryMapToSurrogate(
			object dto,
			out object surrogate);

		/// <summary>Maps a surrogate instance back to its DTO instance.</summary>
		bool TryMapFromSurrogate(
			object surrogate,
			out object dto);
	}
}
