using HereticalSolutions.Metadata;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Flat mutable serialization command. Built by
	/// <see cref="Builders.SerializationCommandBuilder"/>, pushed onto the
	/// serializer's command stack.
	/// </summary>
	public class SerializationCommand
		: ISerializationCommand
	{
		/// <inheritdoc/>
		public ISerializationVisitor Visitor { get; set; }

		/// <inheritdoc/>
		public IFormatSerializer FormatSerializer { get; set; }

		/// <inheritdoc/>
		public IDataConverter DataConverter { get; set; }

		/// <inheritdoc/>
		public ISerializationMedium SerializationMedium { get; set; }

		/// <inheritdoc/>
		public IMetadata Arguments { get; set; }
	}
}
