using System;

namespace HereticalSolutions.Networking.FileTransfer.Unity
{
	/// <summary>
	/// Bridges <see cref="ITransferClient.SnapshotChanged"/> onto a
	/// <see cref="MainThreadDispatcher"/> (R7, spec §4.3): snapshots published
	/// by job runners on thread-pool threads are re-raised from
	/// <see cref="SnapshotDispatched"/>, which fires on the dispatcher's pump
	/// thread in publish order.
	///
	/// The forwarded snapshot is the same immutable instance the client
	/// published — no copying or coalescing. Consumers that only need the
	/// latest state per job should coalesce on their side (e.g. cache by
	/// <see cref="TransferSnapshot.JobId"/> and repaint); the publisher already
	/// throttles to ~250 ms per job (spec §4.7).
	/// </summary>
	public sealed class SnapshotMarshallingForwarder : IDisposable
	{
		private readonly ITransferClient client;

		private readonly MainThreadDispatcher dispatcher;

		/// <summary>
		/// Raised on the dispatcher's pump thread, once per snapshot published
		/// by the client, in publish order. Never raised after
		/// <see cref="Dispose"/> has run to completion.
		/// </summary>
		public event Action<TransferSnapshot> SnapshotDispatched;

		/// <summary>
		/// Subscribes to <paramref name="client"/> and forwards every snapshot
		/// through <paramref name="dispatcher"/>.
		/// </summary>
		public SnapshotMarshallingForwarder(
			ITransferClient client,
			MainThreadDispatcher dispatcher)
		{
			this.client = client
				?? throw new ArgumentNullException(nameof(client));

			this.dispatcher = dispatcher
				?? throw new ArgumentNullException(nameof(dispatcher));

			this.client.SnapshotChanged += OnSnapshotChanged;
		}

		private void OnSnapshotChanged(TransferSnapshot snapshot)
		{
			// Called on a thread-pool thread (documented on the event).
			// Capture the handler list once; the snapshot itself is immutable.
			Action<TransferSnapshot> handler = SnapshotDispatched;

			if (handler == null)
				return;

			dispatcher.Post(() => handler(snapshot));
		}

		/// <summary>
		/// Unsubscribes from the client. Snapshots already queued may still be
		/// dispatched by a subsequent pump; none are queued afterwards.
		/// </summary>
		public void Dispose()
		{
			client.SnapshotChanged -= OnSnapshotChanged;

			SnapshotDispatched = null;
		}
	}
}
