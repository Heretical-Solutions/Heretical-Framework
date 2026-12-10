namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Argument: requests nested-format embedding for a value — the value is
	/// serialized by a scoped child command with a swapped format (and typically
	/// a cached string/bytes medium), then written to the outer medium as a
	/// single value.
	/// </summary>
	public interface IEmbeddingArgument
	{
		/// <summary>
		/// Identifier of the inner format to embed with ("json", "seqbinary-base64", …).
		/// Resolved by the factory/builder that understands the identifier set.
		/// </summary>
		string InnerFormatId { get; }
	}
}
