using System;
using System.IO;

using UnityEngine;

namespace HereticalSolutions.Persistence.Unity
{
	/// <summary>
	/// Path settings: a file relative to <see cref="Application.dataPath"/>.
	/// </summary>
	[Serializable]
	public class FileAtApplicationDataPathSettings
		: IPathSettings
	{
		/// <summary>Path relative to the application data folder.</summary>
		public string RelativePath;

		/// <summary>The application data folder.</summary>
		public string ApplicationDataFolder => Application.dataPath;

		/// <inheritdoc/>
		public string FullPath =>
			Path
				.Combine(
					ApplicationDataFolder,
					RelativePath)
				.SanitizePath();
	}
}
