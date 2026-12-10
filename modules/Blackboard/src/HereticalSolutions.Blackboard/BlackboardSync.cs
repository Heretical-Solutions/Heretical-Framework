using System.Collections.Generic;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Snapshot/delta capture and restore. Operates on a board's LOCAL
	/// entries only (scoped boards keep parent entries out of the
	/// snapshot).
	/// </summary>
	public static class BlackboardSync
	{
		/// <summary>
		/// Captures every mutation since the last capture. Drains the
		/// board's journal.
		/// </summary>
		public static BlackboardDelta CaptureDelta(Blackboard board)
		{
			return new BlackboardDelta(board.DrainJournal());
		}

		/// <summary>
		/// Replays a delta onto a target board inside a single batch.
		/// </summary>
		public static void ApplyDelta(
			Blackboard target,
			BlackboardDelta delta)
		{
			using (target.Batch())
			{
				foreach (var change in delta.Changes)
				{
					switch (change.Kind)
					{
						case BlackboardChangeKind.Added:
						case BlackboardChangeKind.Updated:
							target.SetObject(change.Key, change.NewValue);
							break;

						case BlackboardChangeKind.Removed:
							target.Remove(change.Key.Name);
							break;

						case BlackboardChangeKind.Cleared:
							target.Clear();
							break;
					}
				}
			}
		}

		public static BlackboardSnapshot CaptureSnapshot(Blackboard board)
		{
			var source = board.CloneEntries();

			var entries = new List<BlackboardSnapshot.Entry>(source.Count);

			foreach (var pair in source)
			{
				entries.Add(
					new BlackboardSnapshot.Entry(
						pair.Key,
						pair.Value));
			}

			return new BlackboardSnapshot(entries);
		}

		/// <summary>
		/// Replaces the target board's local content with the snapshot's
		/// content inside a single batch. Snapshot value containers are
		/// cloned on restore so the snapshot can be applied repeatedly.
		/// </summary>
		public static void RestoreSnapshot(
			Blackboard target,
			BlackboardSnapshot snapshot)
		{
			using (target.Batch())
			{
				target.Clear();

				foreach (var entry in snapshot.Entries)
				{
					target.SetValue(
						entry.Key,
						entry.Value.Clone());
				}
			}
		}
	}
}
