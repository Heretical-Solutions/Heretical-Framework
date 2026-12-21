using UnityEngine;

namespace HereticalSolutions.Networking.FileTransfer.Unity
{
	/// <summary>
	/// <see cref="IKeyValueStore"/> over Unity's <see cref="PlayerPrefs"/> —
	/// the Unity-side half of the settings persistence seam (spec §4.3).
	/// All logic lives in <see cref="PlayerPrefsFileTransferSettingsStore"/>;
	/// this type intentionally contains nothing testable.
	/// </summary>
	public sealed class PlayerPrefsKeyValueStore : IKeyValueStore
	{
		/// <inheritdoc/>
		public bool HasKey(string key)
		{
			return PlayerPrefs.HasKey(key);
		}

		/// <inheritdoc/>
		public string GetString(string key)
		{
			return HasKey(key) ? PlayerPrefs.GetString(key) : null;
		}

		/// <inheritdoc/>
		public void SetString(string key, string value)
		{
			PlayerPrefs.SetString(key, value);
		}

		/// <inheritdoc/>
		public void DeleteKey(string key)
		{
			PlayerPrefs.DeleteKey(key);
		}

		/// <inheritdoc/>
		public void Save()
		{
			PlayerPrefs.Save();
		}
	}
}
