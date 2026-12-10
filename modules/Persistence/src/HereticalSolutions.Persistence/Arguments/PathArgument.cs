
// Type aliases shorten the fully qualified references used throughout this file.
namespace HereticalSolutions.Persistence
{
	/// <inheritdoc cref="IPathArgument"/>
	public class PathArgument
		: IPathArgument
	{
		public PathArgument(
			string path)
		{
			Path = path;
		}

		/// <inheritdoc/>
		public string Path { get; }
	}
}
