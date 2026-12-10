using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Bags.Factories;

namespace HereticalSolutions.Bags.Tests
{
	/// <summary>
	/// Behavioural matrix for both bag variants (plain and node-pooled),
	/// exercising them through the <see cref="IBag{T}"/> contract only.
	/// </summary>
	[TestFixture]
	public class BagBehaviourTests
	{
		private static IEnumerable<TestCaseData> BagCases()
		{
			yield return new TestCaseData(
				(Func<IBag<string>>)(() =>
					new BagFactory()
						.BuildLinkedListBag<string>()))
				.SetName("Plain: {m}");

			yield return new TestCaseData(
				(Func<IBag<string>>)(() =>
					new NonAllocBagFactory()
						.BuildNonAllocLinkedListBag<string>()))
				.SetName("NonAlloc: {m}");
		}

		[TestCaseSource(nameof(BagCases))]
		public void Push_ReturnsTrue_AndIncrementsCount(
			Func<IBag<string>> bagFactory)
		{
			var bag = bagFactory();

			Assert.IsTrue(bag.Push("a"));
			Assert.IsTrue(bag.Push("b"));

			Assert.AreEqual(2, bag.Count);
		}

		[TestCaseSource(nameof(BagCases))]
		public void Peek_OnEmpty_ReturnsFalse(
			Func<IBag<string>> bagFactory)
		{
			var bag = bagFactory();

			Assert.IsFalse(bag.Peek(out var instance));
			Assert.IsNull(instance);
		}

		[TestCaseSource(nameof(BagCases))]
		public void Peek_AfterPush_ReturnsContainedElement(
			Func<IBag<string>> bagFactory)
		{
			var bag = bagFactory();

			bag.Push("a");
			bag.Push("b");

			Assert.IsTrue(bag.Peek(out var instance));

			Assert.IsTrue(
				bag.All.Contains(instance),
				"Peeked element must be contained in the bag");

			Assert.AreEqual(
				2,
				bag.Count,
				"Peek must not remove the element");
		}

		[TestCaseSource(nameof(BagCases))]
		public void Pop_RemovesPushedInstance(
			Func<IBag<string>> bagFactory)
		{
			var bag = bagFactory();

			bag.Push("a");
			bag.Push("b");

			Assert.IsTrue(bag.Pop("a"));

			Assert.AreEqual(1, bag.Count);

			CollectionAssert.AreEquivalent(
				new[] { "b" },
				bag.All.ToArray());
		}

		[TestCaseSource(nameof(BagCases))]
		public void Pop_AbsentInstance_ReturnsFalse_AndKeepsCount(
			Func<IBag<string>> bagFactory)
		{
			var bag = bagFactory();

			bag.Push("a");

			Assert.IsFalse(bag.Pop("zzz"));

			Assert.AreEqual(1, bag.Count);
		}

		[TestCaseSource(nameof(BagCases))]
		public void Pop_Duplicates_RemovesOneOccurrenceAtATime(
			Func<IBag<string>> bagFactory)
		{
			var bag = bagFactory();

			bag.Push("a");
			bag.Push("a");

			Assert.AreEqual(2, bag.Count);

			Assert.IsTrue(bag.Pop("a"));
			Assert.AreEqual(1, bag.Count);

			Assert.IsTrue(bag.Pop("a"));
			Assert.AreEqual(0, bag.Count);

			Assert.IsFalse(bag.Pop("a"));
		}

		[TestCaseSource(nameof(BagCases))]
		public void Pop_MatchesEqualButDistinctValues(
			Func<IBag<string>> bagFactory)
		{
			var bag = bagFactory();

			string pushed = new string('a', 3);

			bag.Push(pushed);

			string equalButDistinct = new string('a', 3);

			Assert.AreNotSame(pushed, equalButDistinct);

			Assert.IsTrue(
				bag.Pop(equalButDistinct),
				"Pop must match via EqualityComparer<T>.Default");

			Assert.AreEqual(0, bag.Count);
		}

		[TestCaseSource(nameof(BagCases))]
		public void All_EnumeratesExactlyCurrentContents(
			Func<IBag<string>> bagFactory)
		{
			var bag = bagFactory();

			bag.Push("a");
			bag.Push("b");
			bag.Push("b");

			CollectionAssert.AreEquivalent(
				new[] { "a", "b", "b" },
				bag.All.ToArray());
		}

		[TestCaseSource(nameof(BagCases))]
		public void Clear_EmptiesBag(
			Func<IBag<string>> bagFactory)
		{
			var bag = bagFactory();

			bag.Push("a");
			bag.Push("b");

			bag.Clear();

			Assert.AreEqual(0, bag.Count);

			Assert.IsFalse(bag.Peek(out _));
		}

		[TestCaseSource(nameof(BagCases))]
		public void Churn_KeepsCountAndContentsConsistent(
			Func<IBag<string>> bagFactory)
		{
			var bag = bagFactory();

			var expected = new List<string>();

			for (int i = 0; i < 100; i++)
			{
				string item = $"item{i}";

				bag.Push(item);

				expected.Add(item);

				if (i % 3 == 2)
				{
					string removed = expected[0];

					expected.RemoveAt(0);

					Assert.IsTrue(bag.Pop(removed));
				}
			}

			Assert.AreEqual(expected.Count, bag.Count);

			CollectionAssert.AreEquivalent(
				expected,
				bag.All.ToArray());
		}
	}
}
