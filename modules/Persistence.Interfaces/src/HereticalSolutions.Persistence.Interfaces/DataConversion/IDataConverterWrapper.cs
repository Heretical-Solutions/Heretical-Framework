namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// A data converter that wraps an inner converter. The
	/// builder walks the chain via this interface for validation.
	/// </summary>
	public interface IDataConverterWrapper
	{
		/// <summary>The wrapped inner converter (chain continues downward).</summary>
		IDataConverter Inner { get; }
	}
}
