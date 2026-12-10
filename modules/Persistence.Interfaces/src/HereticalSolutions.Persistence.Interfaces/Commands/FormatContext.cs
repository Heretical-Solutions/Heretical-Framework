using HereticalSolutions.Metadata;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Context passed to format serializers: everything below the visitor layer.
	/// The format never sees the visitor or the command itself.
	/// </summary>
	public readonly struct FormatContext
	{
		/// <summary>The data converter chain head.</summary>
		public readonly IDataConverter DataConverter;

		/// <summary>The storage medium.</summary>
		public readonly ISerializationMedium Medium;

		/// <summary>Strongly-typed operation arguments.</summary>
		public readonly IReadOnlyMetadata Arguments;

		public FormatContext(
			IDataConverter dataConverter,
			ISerializationMedium medium,
			IReadOnlyMetadata arguments)
		{
			DataConverter = dataConverter;
			Medium = medium;
			Arguments = arguments;
		}
	}
}
