using System;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Publishes immutable <see cref="TransferSnapshot"/>s with a ≥250 ms
	/// throttle, bypassed on status transitions (spec §4.7). The runner builds
	/// snapshots under its ownership (chunk map copied on publish — consumers
	/// never observe half-updated job state) and hands them here; the latest
	/// snapshot is always readable via <see cref="Latest"/> even when the event
	/// raise was throttled.
	///
	/// Thread-safe for <see cref="Latest"/>; <see cref="Publish"/> is called
	/// from the runner only. Events are raised on whatever thread the runner
	/// publishes from (thread-pool threads — marshalling is the consumer's
	/// responsibility, documented on <see cref="ITransferClient.SnapshotChanged"/>).
	/// </summary>
	public sealed class SnapshotPublisher
	{
		/// <summary>Default minimum interval between throttled raises (spec §4.7).</summary>
		public static readonly TimeSpan DefaultMinInterval = TimeSpan.FromMilliseconds(250);

		private readonly TimeSpan minInterval;

		private readonly Func<DateTime> utcNow;

		private readonly object sync = new object();

		private TransferSnapshot latest;

		private DateTime lastRaiseUtc;

		private bool hasRaised;

		/// <summary>Creates a publisher with the default 250 ms throttle.</summary>
		public SnapshotPublisher()
			: this(DefaultMinInterval, null)
		{
		}

		/// <summary>
		/// Creates a publisher. <paramref name="utcNow"/> is a testability seam
		/// (null = <see cref="DateTime.UtcNow"/>).
		/// </summary>
		public SnapshotPublisher(TimeSpan minInterval, Func<DateTime> utcNow)
		{
			this.minInterval = minInterval;

			this.utcNow = utcNow ?? (() => DateTime.UtcNow);
		}

		/// <summary>Raised when a snapshot is published (throttled / on transition).</summary>
		public event Action<TransferSnapshot> SnapshotChanged;

		/// <summary>Last snapshot handed to the publisher; null before the first publish.</summary>
		public TransferSnapshot Latest
		{
			get
			{
				lock (sync)
				{
					return latest;
				}
			}
		}

		/// <summary>
		/// Publishes a snapshot. <paramref name="isTransition"/> bypasses the
		/// throttle (status transitions are always raised immediately, spec §4.7).
		/// Throttled publishes still update <see cref="Latest"/>.
		/// </summary>
		/// <returns>True when the snapshot was raised to subscribers.</returns>
		public bool Publish(TransferSnapshot snapshot, bool isTransition)
		{
			if (snapshot == null)
				throw new ArgumentNullException(nameof(snapshot));

			bool raise;

			lock (sync)
			{
				latest = snapshot;

				if (isTransition || !hasRaised)
				{
					raise = true;
				}
				else
				{
					raise = (utcNow() - lastRaiseUtc) >= minInterval;
				}

				if (raise)
				{
					lastRaiseUtc = utcNow();

					hasRaised = true;
				}
			}

			if (raise)
			{
				SnapshotChanged?.Invoke(snapshot);
			}

			return raise;
		}
	}
}
