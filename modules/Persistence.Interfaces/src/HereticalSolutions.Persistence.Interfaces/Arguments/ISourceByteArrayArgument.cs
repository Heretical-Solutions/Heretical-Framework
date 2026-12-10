namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Argument: the source byte array for block operations that read from a
	/// caller-provided buffer instead of the medium's own content.
	/// </summary>
	public interface ISourceByteArrayArgument
	{
		/// <summary>The caller-provided source buffer.</summary>
		byte[] Source { get; }
	}
}
