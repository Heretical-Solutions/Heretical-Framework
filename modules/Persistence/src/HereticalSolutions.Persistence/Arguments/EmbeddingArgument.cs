
// Type aliases shorten the fully qualified references used throughout this file.
namespace HereticalSolutions.Persistence
{
	/// <inheritdoc cref="IEmbeddingArgument"/>
	public class EmbeddingArgument
		: IEmbeddingArgument
	{
		public EmbeddingArgument(
			string innerFormatId)
		{
			InnerFormatId = innerFormatId;
		}

		/// <inheritdoc/>
		public string InnerFormatId { get; }
	}
}
