using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Blackboard;

using NUnit.Framework;

namespace HereticalSolutions.Blackboard.Tests
{
	[TestFixture]
	public class BlackboardConcurrencyTests
	{
		private static readonly BlackboardKey<int> Counter
			= new BlackboardKey<int>("counter");

		[Test]
		public async Task ConcurrentWrites_PreserveAllUniqueKeys()
		{
			var board = new ConcurrentBlackboard();
			var keys = Enumerable.Range(0, 32)
				.Select(index => new BlackboardKey<int>($"key-{index}"))
				.ToArray();

			await Task.WhenAll(keys.Select(async (key, index) =>
			{
				await Task.Yield();
				for (int value = 0; value < 25; value++)
					board.Set(key, value);
			}));

			Assert.AreEqual(32, board.Keys.Count());
			foreach (var key in keys)
				Assert.AreEqual(24, board.Get(key));
		}

		[Test]
		public void ConcurrentNotifications_AllowReentrantReadsAndWrites()
		{
			var board = new ConcurrentBlackboard();
			int notifications = 0;
			board.OnChanged += change =>
			{
				if (change.Kind == BlackboardChangeKind.Added)
				{
					Assert.AreEqual(42, board.Get(Counter));
					board.Set(Counter, 43);
				}

				notifications++;
			};

			Assert.DoesNotThrow(() => board.Set(Counter, 42));
			Assert.AreEqual(43, board.Get(Counter));
			Assert.AreEqual(2, notifications);
		}

		[Test]
		public void SnapshotRestore_DoesNotAliasBoardValues()
		{
			var board = new Blackboard();
			board.Set(Counter, 100);
			var snapshot = BlackboardSync.CaptureSnapshot(board);

			board.Set(Counter, 1);
			BlackboardSync.RestoreSnapshot(board, snapshot);
			Assert.AreEqual(100, board.Get(Counter));

			board.Set(Counter, 2);
			BlackboardSync.RestoreSnapshot(board, snapshot);
			Assert.AreEqual(100, board.Get(Counter));
			Assert.AreEqual(100, snapshot.Entries.Single().Value.GetValueObject());
		}
	}
}
