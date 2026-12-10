namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// A surrogate key/value pair whose members are embedded (pre-serialized)
	/// strings. The DictionaryVisitor's Path B fills these via the embedding
	/// mechanism (scoped child command); the format's surrogate map declares the
	/// type pairing and creates the shell.
	/// </summary>
	public interface IEmbeddedKeyValuePair
	{
		/// <summary>The key, serialized to string via embedding.</summary>
		string Key { get; set; }

		/// <summary>The value, serialized to string via embedding.</summary>
		string Value { get; set; }
	}
}
