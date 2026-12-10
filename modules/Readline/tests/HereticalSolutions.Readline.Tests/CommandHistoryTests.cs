using NUnit.Framework;

namespace HereticalSolutions.Readline.Tests
{
	[TestFixture]
	public class CommandHistoryTests
	{
		private CommandHistory history;

		[SetUp]
		public void SetUp()
		{
			history = new CommandHistory(3);
		}

		[Test]
		public void Add_SkipsEmptyAndConsecutiveDuplicates()
		{
			history.Add("a");
			history.Add("a"); // consecutive dup
			history.Add(" ");
			history.Add(null);

			Assert.AreEqual(1, history.Count);
		}

		[Test]
		public void Add_AllowsNonConsecutiveDuplicates()
		{
			history.Add("a");
			history.Add("b");
			history.Add("a");

			Assert.AreEqual(3, history.Count);
		}

		[Test]
		public void EvictsOldest_WhenFull()
		{
			history.Add("a");
			history.Add("b");
			history.Add("c");
			history.Add("d"); // evicts "a"

			var all = history.GetAll();

			Assert.AreEqual(3, all.Length);
			Assert.AreEqual("b", all[0]);
			Assert.AreEqual("d", all[2]);
		}

		[Test]
		public void Previous_FromEnd_YieldsMostRecent()
		{
			history.Add("a");
			history.Add("b");

			Assert.IsTrue(history.TryGetPrevious(out var cmd));
			Assert.AreEqual("b", cmd);
		}

		[Test]
		public void Previous_WalksBack()
		{
			history.Add("a");
			history.Add("b");

			history.TryGetPrevious(out _); // b
			history.TryGetPrevious(out var cmd);

			Assert.AreEqual("a", cmd);
		}

		[Test]
		public void Next_PastEnd_ReturnsFalseAndResets()
		{
			history.Add("a");

			history.TryGetPrevious(out _); // a

			Assert.IsFalse(history.TryGetNext(out _));

			// Cursor reset; previous again yields most recent.
			Assert.IsTrue(history.TryGetPrevious(out var cmd));
			Assert.AreEqual("a", cmd);
		}

		[Test]
		public void Search_FindsSubstring()
		{
			history.Add("spawn cube");
			history.Add("timescale 2");
			history.Add("spawn sphere");

			var results = history.Search("spawn");

			Assert.AreEqual(2, results.Length);
		}

		[Test]
		public void Clear_EmptiesAll()
		{
			history.Add("a");

			history.Clear();

			Assert.AreEqual(0, history.Count);
			Assert.AreEqual(0, history.GetAll().Length);
		}
	}
}
