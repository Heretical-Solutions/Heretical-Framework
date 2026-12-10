namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Path configuration for file-based mediums.
	/// </summary>
	public interface IPathSettings
	{
		/// <summary>The fully-resolved configured path.</summary>
		string FullPath { get; }
	}
}
