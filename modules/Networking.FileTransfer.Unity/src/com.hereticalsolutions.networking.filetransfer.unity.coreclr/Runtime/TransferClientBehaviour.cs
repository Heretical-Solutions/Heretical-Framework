using UnityEngine;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Networking.FileTransfer.Unity
{
	/// <summary>
	/// MonoBehaviour host that owns a <see cref="TransferClient"/> lifetime for
	/// scene use (R10, spec §4.3).
	///
	/// Responsibilities:
	///  - composes the client in <see cref="Awake"/> via
	///    <see cref="FileTransferUnityComposition"/> (PlayerPrefs-backed settings
	///    when <see cref="persistSettings"/> is on);
	///  - marshals <see cref="ITransferClient.SnapshotChanged"/> onto the main
	///    thread through a <see cref="MainThreadDispatcher"/> pumped from
	///    <see cref="Update"/> (R7) — subscribe to
	///    <see cref="SnapshotDispatched"/>, never to the client directly;
	///  - disposes the client in <see cref="OnDisable"/> and
	///    <see cref="OnDestroy"/>: domain reload on play/compile fires
	///    OnDisable on every loaded behaviour, and Dispose cancels all jobs and
	///    flushes checkpoints, so resume-after-reload is exactly the checkpoint
	///    path (spec §7).
	///
	/// Logger: assign <see cref="logger"/> before Awake runs (e.g. from a
	/// composition root) to route core logging through the framework's
	/// <see cref="ILogger"/> pipeline (D3); null disables logging.
	/// </summary>
	[AddComponentMenu("Heretical Solutions/Networking/File Transfer Client")]
	public sealed class TransferClientBehaviour : MonoBehaviour
	{
		[Tooltip(
			"Load/save client-wide FileTransferSettings via PlayerPrefs " +
			"(PlayerPrefsFileTransferSettingsStore).")]
		[SerializeField]
		private bool persistSettings = true;

		private ILogger logger;

		private TransferClient client;

		private MainThreadDispatcher dispatcher;

		private SnapshotMarshallingForwarder forwarder;

		/// <summary>
		/// Raised on the main thread (from <see cref="Update"/>), once per
		/// snapshot published by the client, in publish order.
		/// </summary>
		public event System.Action<TransferSnapshot> SnapshotDispatched;

		/// <summary>
		/// Framework logger injected at composition (D3). Must be assigned
		/// before <see cref="Awake"/> to affect the composed client.
		/// </summary>
		public ILogger Logger
		{
			get { return logger; }
			set { logger = value; }
		}

		/// <summary>Whether client-wide settings persist via PlayerPrefs.</summary>
		public bool PersistSettings
		{
			get { return persistSettings; }
			set { persistSettings = value; }
		}

		/// <summary>The owned client. Never null between Awake and disposal.</summary>
		public ITransferClient Client
		{
			get { return client; }
		}

		/// <summary>The main-thread dispatcher this behaviour pumps.</summary>
		public MainThreadDispatcher Dispatcher
		{
			get { return dispatcher; }
		}

		private void Awake()
		{
			EnsureComposed();
		}

		private void Update()
		{
			dispatcher?.Pump();
		}

		private void OnDisable()
		{
			// R10: domain reload fires OnDisable; tear down immediately so
			// checkpoints are flushed while the pre-reload domain is intact.
			ShutdownClient();
		}

		private void OnDestroy()
		{
			ShutdownClient();
		}

		private void EnsureComposed()
		{
			if (client != null)
				return;

			dispatcher = new MainThreadDispatcher();

			client = FileTransferUnityComposition.CreateClient(
				persistSettings,
				logger);

			forwarder = new SnapshotMarshallingForwarder(client, dispatcher);

			forwarder.SnapshotDispatched += snapshot =>
				SnapshotDispatched?.Invoke(snapshot);
		}

		private void ShutdownClient()
		{
			forwarder?.Dispose();
			forwarder = null;

			// Dispose cancels all jobs and flushes checkpoints (R10); the
			// checkpoint path is how transfers resume after the reload.
			client?.Dispose();
			client = null;

			dispatcher?.Dispose();
			dispatcher = null;
		}
	}
}
