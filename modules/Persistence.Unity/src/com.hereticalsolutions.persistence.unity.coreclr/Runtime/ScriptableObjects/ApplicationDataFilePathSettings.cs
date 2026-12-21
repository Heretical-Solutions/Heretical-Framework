using UnityEngine;

namespace HereticalSolutions.Persistence.Unity
{
	/// <summary>
	/// ScriptableObject wrapper for <see cref="FileAtApplicationDataPathSettings"/>.
	/// </summary>
	[CreateAssetMenu(fileName = "ApplicationDataFilePathSettings", menuName = "Settings/Persistence/Application data path settings", order = 2)]
	public class ApplicationDataFilePathSettings
		: ScriptableObject,
		  IPathSettings
	{
		[SerializeField]
		public FileAtApplicationDataPathSettings Settings;

		/// <inheritdoc/>
		public string FullPath => Settings.FullPath;
	}
}
