using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// A single change event emitted by <see cref="AssetTracker"/>. Events are
	/// <b>queued</b> during a scan and drained by the host (so downstream
	/// processing can batch), not delivered synchronously mid-scan.
	/// </summary>
	public readonly struct AssetChangeEvent
	{
		/// <summary>Creates the event.</summary>
		public AssetChangeEvent(
			AssetChangeKind kind,
			string filePath,
			string oldFilePath,
			AssetMetadata metadata)
		{
			Kind = kind;
			FilePath = filePath;
			OldFilePath = oldFilePath;
			Metadata = metadata;
		}

		/// <summary>The classified change.</summary>
		public AssetChangeKind Kind { get; }

		/// <summary>Normalized absolute path of the file after the change.</summary>
		public string FilePath { get; }

		/// <summary>
		/// Normalized absolute path of the file before the change (moves and
		/// renames only; null otherwise).
		/// </summary>
		public string OldFilePath { get; }

		/// <summary>
		/// Metadata after the change. For <see cref="AssetChangeKind.Deleted"/>
		/// this is the last known metadata before removal.
		/// </summary>
		public AssetMetadata Metadata { get; }

		/// <inheritdoc/>
		public override string ToString()
		{
			return OldFilePath != null
				? Kind + "(" + OldFilePath + " -> " + FilePath + ")"
				: Kind + "(" + FilePath + ")";
		}
	}

	/// <summary>
	/// Queued change events from the last scan. The host calls
	/// <see cref="Drain"/> after a scan to deliver the batch.
	/// </summary>
	public sealed class AssetChangeEventQueue
	{
		private readonly List<AssetChangeEvent> pending = new List<AssetChangeEvent>();

		/// <summary>Subscribes to drained events.</summary>
		public event Action<AssetChangeEvent> OnEvent;

		/// <summary>Queued, undelivered events.</summary>
		public IReadOnlyList<AssetChangeEvent> Pending
		{
			get { return pending; }
		}

		/// <summary>Queues an event (called by the tracker during scans).</summary>
		internal void Enqueue(AssetChangeEvent changeEvent)
		{
			pending.Add(changeEvent);
		}

		/// <summary>Delivers all pending events to subscribers and clears the queue.</summary>
		public void Drain()
		{
			AssetChangeEvent[] snapshot = pending.ToArray();

			pending.Clear();

			for (int i = 0; i < snapshot.Length; i++)
				OnEvent?.Invoke(snapshot[i]);
		}

		/// <summary>Clears the queue without delivering.</summary>
		public void Clear()
		{
			pending.Clear();
		}
	}
}
