using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Blackboard;

namespace HereticalSolutions.Blackboard.Tests
{
	[TestFixture]
	public class BlackboardSyncTests
	{
		private static readonly BlackboardKey<int> Health
			= new BlackboardKey<int>("health");

		private static readonly BlackboardKey<float> Speed
			= new BlackboardKey<float>("speed");

		[Test]
		public void Delta_ReplaysOntoTarget()
		{
			var source = new Blackboard();
			var target = new Blackboard();

			// Establish identical baseline and drain both journals.
			source.Set(Health, 100);
			target.Set(Health, 100);

			BlackboardSync.CaptureDelta(source);
			BlackboardSync.CaptureDelta(target);

			source.Set(Health, 50);
			source.Set(Speed, 5f);
			source.Remove(Health);

			var delta = BlackboardSync.CaptureDelta(source);

			Assert.AreEqual(3, delta.Changes.Count);

			BlackboardSync.ApplyDelta(target, delta);

			Assert.IsFalse(target.Has(Health));
			Assert.IsTrue(target.Has(Speed));
			Assert.AreEqual(5f, target.Get(Speed));
		}

		[Test]
		public void CaptureDelta_DrainsJournal()
		{
			var board = new Blackboard();

			board.Set(Health, 100);

			var first = BlackboardSync.CaptureDelta(board);
			Assert.AreEqual(1, first.Changes.Count);

			var second = BlackboardSync.CaptureDelta(board);
			Assert.AreEqual(0, second.Changes.Count);
		}

		[Test]
		public void Snapshot_CapturesAndRestores()
		{
			var board = new Blackboard();

			board.Set(Health, 100);
			board.Set(Speed, 5f);

			var snapshot = BlackboardSync.CaptureSnapshot(board);

			Assert.AreEqual(2, snapshot.Entries.Count);

			board.Set(Health, 1);
			board.Remove(Speed);

			BlackboardSync.RestoreSnapshot(board, snapshot);

			Assert.AreEqual(100, board.Get(Health));
			Assert.AreEqual(5f, board.Get(Speed));
		}

		[Test]
		public void Snapshot_IsolatedFromLaterMutations()
		{
			var board = new Blackboard();

			board.Set(Health, 100);

			var snapshot = BlackboardSync.CaptureSnapshot(board);

			board.Set(Health, 1);

			var snapshotEntry = snapshot.Entries.First(e => e.Key.Name == "health");

			Assert.AreEqual(100, snapshotEntry.Value.GetValueObject());
		}

		[Test]
		public void ApplyDelta_FiresBatchedNotifications()
		{
			var source = new Blackboard();
			var target = new Blackboard();

			BlackboardSync.CaptureDelta(target);

			source.Set(Health, 100);
			source.Set(Speed, 5f);

			var delta = BlackboardSync.CaptureDelta(source);

			var changes = new List<BlackboardChange>();
			target.OnChanged += changes.Add;

			BlackboardSync.ApplyDelta(target, delta);

			Assert.AreEqual(2, changes.Count);
		}

		[Test]
		public void RecordChangesDisabled_CapturesNothing()
		{
			var board = new Blackboard();

			board.RecordChanges = false;

			board.Set(Health, 100);

			var delta = BlackboardSync.CaptureDelta(board);

			Assert.AreEqual(0, delta.Changes.Count);
		}
	}
}
