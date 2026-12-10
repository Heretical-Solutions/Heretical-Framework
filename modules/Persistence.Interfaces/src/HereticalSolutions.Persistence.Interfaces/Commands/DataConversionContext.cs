using HereticalSolutions.Metadata;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Context passed to data converters: the medium and the arguments. The
	/// converter never sees the format or the visitor.
	/// </summary>
	public readonly struct DataConversionContext
	{
		/// <summary>The storage medium.</summary>
		public readonly ISerializationMedium Medium;

		/// <summary>Strongly-typed operation arguments.</summary>
		public readonly IReadOnlyMetadata Arguments;

		public DataConversionContext(
			ISerializationMedium medium,
			IReadOnlyMetadata arguments)
		{
			Medium = medium;
			Arguments = arguments;
		}
	}
}
