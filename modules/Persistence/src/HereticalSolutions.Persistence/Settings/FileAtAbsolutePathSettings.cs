using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Path settings: a file at an absolute path.
	/// </summary>
	[Serializable]
	public class FileAtAbsolutePathSettings
		: IPathSettings
	{
		/// <summary>The absolute path.</summary>
		public string Path;

		/// <inheritdoc/>
		public string FullPath => Path;
	}
}
