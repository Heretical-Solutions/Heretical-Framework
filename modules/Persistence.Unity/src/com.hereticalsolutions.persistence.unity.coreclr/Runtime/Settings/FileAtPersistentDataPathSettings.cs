using System;
using System.IO;

using UnityEngine;

namespace HereticalSolutions.Persistence.Unity
{
	/// <summary>
	/// Path settings: a file relative to <see cref="Application.persistentDataPath"/>.
	/// </summary>
	[Serializable]
	public class FileAtPersistentDataPathSettings
		: IPathSettings
	{
		/// <summary>Path relative to the persistent data folder.</summary>
		public string RelativePath;

		/// <summary>The persistent data folder.</summary>
		public string PersistentDataFolder => Application.persistentDataPath;

		/// <inheritdoc/>
		public string FullPath =>
			Path
				.Combine(
					PersistentDataFolder,
					RelativePath)
				.SanitizePath();
	}
}
