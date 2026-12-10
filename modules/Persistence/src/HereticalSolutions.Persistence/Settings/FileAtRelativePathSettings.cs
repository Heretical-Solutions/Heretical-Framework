using System;
using System.IO;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Path settings: a file relative to an absolute folder.
	/// </summary>
	[Serializable]
	public class FileAtRelativePathSettings
		: IPathSettings
	{
		/// <summary>The absolute folder the path is relative to.</summary>
		public string AbsoluteFolderPath;

		/// <summary>The relative path within the folder.</summary>
		public string RelativePath;

		/// <inheritdoc/>
		public string FullPath =>
			Path
				.Combine(
					AbsoluteFolderPath,
					RelativePath)
				.SanitizePath();
	}
}
