using System.Collections.Generic;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.FileTransfer.Unity
{
	/// <summary>
	/// Composition root for the Unity-side file transfer client (spec §4.3 seam).
	///
	/// Settings persistence: when <paramref name="persistSettings"/> is true the
	/// client-wide <see cref="FileTransferSettings"/> are loaded from the
	/// PlayerPrefs-backed <see cref="PlayerPrefsFileTransferSettingsStore"/>
	/// (absent/corrupt values fall back to <see cref="FileTransferSettings"/>
	/// defaults) and saved back via <see cref="SaveSettings"/>.
	///
	/// HTTP: the core's protocol-handler contract is HTTP-agnostic and
	/// <see cref="TransferClient"/> always registers its built-in
	/// <c>System.Net.Http.HttpClient</c>-based handler (valid on Unity 6's .NET
	/// Standard 2.1 profile; per stage-0 notes, no UnityWebRequest rewrite is
	/// required). <paramref name="additionalHandlers"/> is the injection seam
	/// for a different transport later: injected handlers take precedence over
	/// the built-in one for the URLs they claim. This stage ships no Unity-side
	/// handler of its own — that would duplicate the green HTTP stack for zero
	/// behavior gain.
	///
	/// Logging: <paramref name="logger"/> is a framework
	/// <see cref="ILogger"/>/<c>ILoggerResolver</c>-produced logger, injected by
	/// the caller per D3 (no bridge type).
	/// </summary>
	public static class FileTransferUnityComposition
	{
		/// <summary>
		/// Creates a <see cref="TransferClient"/> for Unity consumption.
		/// </summary>
		/// <param name="persistSettings">
		/// Load persisted PlayerPrefs settings when true; pure defaults when false.
		/// </param>
		/// <param name="logger">Framework logger (D3); null disables logging.</param>
		/// <param name="additionalHandlers">
		/// Optional extra protocol handlers; they win over the built-in HTTP
		/// handler for the URLs they claim.
		/// </param>
		public static TransferClient CreateClient(
			bool persistSettings = true,
			ILogger logger = null,
			IEnumerable<IProtocolHandler> additionalHandlers = null)
		{
			FileTransferSettings settings = LoadSettings(persistSettings);

			return CreateClient(settings, logger, additionalHandlers);
		}

		/// <summary>
		/// Creates a <see cref="TransferClient"/> over explicit settings.
		/// </summary>
		public static TransferClient CreateClient(
			FileTransferSettings settings,
			ILogger logger = null,
			IEnumerable<IProtocolHandler> additionalHandlers = null)
		{
			return new TransferClient(
				settings,
				new BufferPool(),
				new CheckpointStore(
					new CheckpointJsonSerializer(),
					settings.CheckpointMinIntervalMs,
					logger),
				additionalHandlers,
				logger);
		}

		/// <summary>Loads persisted settings, or defaults when not persisted.</summary>
		public static FileTransferSettings LoadSettings(bool persistSettings = true)
		{
			if (!persistSettings)
				return new FileTransferSettings();

			return CreateSettingsStore().Load();
		}

		/// <summary>Persists settings to PlayerPrefs and flushes.</summary>
		public static void SaveSettings(FileTransferSettings settings)
		{
			CreateSettingsStore().Save(settings);
		}

		/// <summary>The settings store used by the composition root.</summary>
		public static PlayerPrefsFileTransferSettingsStore CreateSettingsStore()
		{
			return new PlayerPrefsFileTransferSettingsStore(
				new PlayerPrefsKeyValueStore());
		}
	}
}
