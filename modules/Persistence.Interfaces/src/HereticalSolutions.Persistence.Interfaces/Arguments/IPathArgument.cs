namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Argument: the operation targets a specific file path (overrides the
	/// medium's configured path for this command).
	/// </summary>
	public interface IPathArgument
	{
		/// <summary>The target path (absolute or medium-relative, per the medium).</summary>
		string Path { get; }
	}
}
