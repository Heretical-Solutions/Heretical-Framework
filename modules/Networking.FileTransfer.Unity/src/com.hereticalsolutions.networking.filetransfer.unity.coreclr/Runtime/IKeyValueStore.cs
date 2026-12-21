namespace HereticalSolutions.Networking.FileTransfer.Unity
{
	/// <summary>
	/// Minimal string key/value store abstraction used by
	/// <see cref="PlayerPrefsFileTransferSettingsStore"/>.
	///
	/// The seam keeps the persistence policy (key scheme, value formats, corrupt
	/// value tolerance) unit-testable under plain NUnit — the core test host has
	/// no UnityEngine, so <c>PlayerPrefs</c> itself cannot be exercised there.
	/// The Unity-side implementation is
	/// <see cref="PlayerPrefsKeyValueStore"/>, a one-line-per-call wrapper.
	/// </summary>
	public interface IKeyValueStore
	{
		/// <summary>True when a value is stored under <paramref name="key"/>.</summary>
		bool HasKey(string key);

		/// <summary>Stored value; null when the key is absent.</summary>
		string GetString(string key);

		/// <summary>Stores <paramref name="value"/> under <paramref name="key"/>.</summary>
		void SetString(string key, string value);

		/// <summary>Removes <paramref name="key"/> when present.</summary>
		void DeleteKey(string key);

		/// <summary>Flushes buffered writes to disk (may be a no-op).</summary>
		void Save();
	}
}
