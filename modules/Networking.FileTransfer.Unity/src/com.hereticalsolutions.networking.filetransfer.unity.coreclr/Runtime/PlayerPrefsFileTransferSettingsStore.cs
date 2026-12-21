using System;
using System.Globalization;

namespace HereticalSolutions.Networking.FileTransfer.Unity
{
	/// <summary>
	/// PlayerPrefs-backed persistence for <see cref="FileTransferSettings"/>
	/// (spec §4.3: settings persistence in the Unity layer).
	///
	/// Every settings field is stored as one invariant-culture string under a
	/// shared key prefix, so all value kinds (int / long / bool / enum / string)
	/// go through the same string-keyed store. Loading is tolerant by design:
	/// absent keys, unparseable values and unknown enum names leave the
	/// corresponding field at its <see cref="FileTransferSettings"/> default,
	/// so a stale or hand-edited PlayerPrefs entry can never break the editor.
	///
	/// Engine-independent on purpose: persistence goes through
	/// <see cref="IKeyValueStore"/> (<see cref="PlayerPrefsKeyValueStore"/> in
	/// Unity), which keeps the round-trip NUnit-testable without a Unity host.
	/// </summary>
	public sealed class PlayerPrefsFileTransferSettingsStore
	{
		/// <summary>Default key prefix under which all settings are stored.</summary>
		public const string DefaultKeyPrefix = "Heretical.FileTransferV2.Settings.";

		private const string ChunkSizeKey = "ChunkSizeBytes";
		private const string MaxChannelsKey = "MaxChannels";
		private const string IoBufferSizeKey = "IoBufferSize";
		private const string MaxChunkRetriesKey = "MaxChunkRetries";
		private const string MaxRetryDelayMsKey = "MaxRetryDelayMs";
		private const string ConnectTimeoutMsKey = "ConnectTimeoutMs";
		private const string AllowStreamFallbackKey = "AllowStreamFallback";
		private const string WriteCheckpointsKey = "WriteCheckpoints";
		private const string CheckpointMinIntervalMsKey = "CheckpointMinIntervalMs";
		private const string UserAgentKey = "UserAgent";
		private const string ChecksumTypeKey = "ChecksumType";

		private readonly IKeyValueStore store;

		private readonly string keyPrefix;

		/// <summary>Creates a store over the default PlayerPrefs key prefix.</summary>
		public PlayerPrefsFileTransferSettingsStore(IKeyValueStore store)
			: this(store, DefaultKeyPrefix)
		{
		}

		/// <summary>
		/// Creates a store over a custom key prefix (used by tests and by tools
		/// that want an isolated settings namespace).
		/// </summary>
		public PlayerPrefsFileTransferSettingsStore(
			IKeyValueStore store,
			string keyPrefix)
		{
			this.store = store
				?? throw new ArgumentNullException(nameof(store));

			this.keyPrefix = keyPrefix
				?? throw new ArgumentNullException(nameof(keyPrefix));
		}

		/// <summary>
		/// Loads the persisted settings. Fields without a stored (or parseable)
		/// value keep their <see cref="FileTransferSettings"/> defaults.
		/// Never throws on corrupt data.
		/// </summary>
		public FileTransferSettings Load()
		{
			var settings = new FileTransferSettings();

			settings.ChunkSizeBytes = ReadInt(
				ChunkSizeKey, settings.ChunkSizeBytes);

			settings.MaxChannels = ReadInt(
				MaxChannelsKey, settings.MaxChannels);

			settings.IoBufferSize = ReadInt(
				IoBufferSizeKey, settings.IoBufferSize);

			settings.MaxChunkRetries = ReadInt(
				MaxChunkRetriesKey, settings.MaxChunkRetries);

			settings.MaxRetryDelayMs = ReadInt(
				MaxRetryDelayMsKey, settings.MaxRetryDelayMs);

			settings.ConnectTimeoutMs = ReadInt(
				ConnectTimeoutMsKey, settings.ConnectTimeoutMs);

			settings.AllowStreamFallback = ReadBool(
				AllowStreamFallbackKey, settings.AllowStreamFallback);

			settings.WriteCheckpoints = ReadBool(
				WriteCheckpointsKey, settings.WriteCheckpoints);

			settings.CheckpointMinIntervalMs = ReadInt(
				CheckpointMinIntervalMsKey, settings.CheckpointMinIntervalMs);

			string userAgent = store.GetString(keyPrefix + UserAgentKey);

			if (userAgent != null)
				settings.UserAgent = userAgent;

			string checksumType = store.GetString(keyPrefix + ChecksumTypeKey);

			if (checksumType != null
				&& Enum.TryParse(checksumType, out EChecksumType parsed))
			{
				settings.ChecksumType = parsed;
			}

			return settings;
		}

		/// <summary>
		/// Persists every settings field and flushes the store
		/// (<see cref="IKeyValueStore.Save"/>).
		/// </summary>
		public void Save(FileTransferSettings settings)
		{
			if (settings == null)
				throw new ArgumentNullException(nameof(settings));

			WriteInt(ChunkSizeKey, settings.ChunkSizeBytes);
			WriteInt(MaxChannelsKey, settings.MaxChannels);
			WriteInt(IoBufferSizeKey, settings.IoBufferSize);
			WriteInt(MaxChunkRetriesKey, settings.MaxChunkRetries);
			WriteInt(MaxRetryDelayMsKey, settings.MaxRetryDelayMs);
			WriteInt(ConnectTimeoutMsKey, settings.ConnectTimeoutMs);
			WriteBool(AllowStreamFallbackKey, settings.AllowStreamFallback);
			WriteBool(WriteCheckpointsKey, settings.WriteCheckpoints);
			WriteInt(CheckpointMinIntervalMsKey, settings.CheckpointMinIntervalMs);

			store.SetString(
				keyPrefix + UserAgentKey,
				settings.UserAgent ?? string.Empty);

			store.SetString(
				keyPrefix + ChecksumTypeKey,
				settings.ChecksumType.ToString());

			store.Save();
		}

		/// <summary>
		/// Removes every persisted settings key under this store's prefix and
		/// flushes the store. The next <see cref="Load"/> returns pure defaults.
		/// </summary>
		public void DeleteAll()
		{
			store.DeleteKey(keyPrefix + ChunkSizeKey);
			store.DeleteKey(keyPrefix + MaxChannelsKey);
			store.DeleteKey(keyPrefix + IoBufferSizeKey);
			store.DeleteKey(keyPrefix + MaxChunkRetriesKey);
			store.DeleteKey(keyPrefix + MaxRetryDelayMsKey);
			store.DeleteKey(keyPrefix + ConnectTimeoutMsKey);
			store.DeleteKey(keyPrefix + AllowStreamFallbackKey);
			store.DeleteKey(keyPrefix + WriteCheckpointsKey);
			store.DeleteKey(keyPrefix + CheckpointMinIntervalMsKey);
			store.DeleteKey(keyPrefix + UserAgentKey);
			store.DeleteKey(keyPrefix + ChecksumTypeKey);

			store.Save();
		}

		private int ReadInt(string key, int fallback)
		{
			string raw = store.GetString(keyPrefix + key);

			if (raw != null
				&& int.TryParse(
					raw,
					NumberStyles.Integer,
					CultureInfo.InvariantCulture,
					out int value))
			{
				return value;
			}

			return fallback;
		}

		private bool ReadBool(string key, bool fallback)
		{
			string raw = store.GetString(keyPrefix + key);

			if (raw != null && bool.TryParse(raw, out bool value))
				return value;

			return fallback;
		}

		private void WriteInt(string key, int value)
		{
			store.SetString(
				keyPrefix + key,
				value.ToString(CultureInfo.InvariantCulture));
		}

		private void WriteBool(string key, bool value)
		{
			store.SetString(
				keyPrefix + key,
				value ? bool.TrueString : bool.FalseString);
		}
	}
}
