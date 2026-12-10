using System;
using System.IO;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Path settings: a file relative to the OS temp folder.
	/// Works on Windows and Linux only.
	/// </summary>
	[Serializable]
	public class FileAtTempPathSettings
		: IPathSettings
	{
		/// <summary>The relative path within the temp folder.</summary>
		public string RelativePath;

		/// <summary>The OS temp folder.</summary>
		public string TempFolder => Path.GetTempPath();

		/// <inheritdoc/>
		public string FullPath =>
			Path
				.Combine(
					TempFolder,
					RelativePath)
				.SanitizePath();
	}
}
