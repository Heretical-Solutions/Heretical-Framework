using UnityEngine;

namespace HereticalSolutions.Persistence.Unity
{
	/// <summary>
	/// ScriptableObject wrapper for <see cref="FileAtPersistentDataPathSettings"/>.
	/// </summary>
	[CreateAssetMenu(fileName = "PersistentDataFilePathSettings", menuName = "Settings/Persistence/Persistent data path settings", order = 3)]
	public class PersistentDataFilePathSettings
		: ScriptableObject,
		  IPathSettings
	{
		[SerializeField]
		public FileAtPersistentDataPathSettings Settings;

		/// <inheritdoc/>
		public string FullPath => Settings.FullPath;
	}
}
