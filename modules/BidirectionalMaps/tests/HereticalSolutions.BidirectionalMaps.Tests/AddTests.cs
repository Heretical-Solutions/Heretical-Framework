using System;

using NUnit.Framework;

using HereticalSolutions.BidirectionalMaps.Factories;

namespace HereticalSolutions.BidirectionalMaps.Tests
{
	[TestFixture]
	public class AddTests
	{
		private static IBidirectionalMap<string, int> CreateMap()
		{
			return new BidirectionalMapFactory(null)
				.BuildDictionaryBidirectionalMap<string, int>();
		}

		[Test]
		public void Add_MakesBothDirectionsResolvable()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void Add_DuplicateLeft_ThrowsAndKeepsStateUnchanged()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.Throws<ArgumentException>(
				() => map.Add("a", 2));

			Assert.AreEqual(1, map.Count);
			Assert.AreEqual(1, map.GetRight("a"));
			Assert.IsFalse(map.HasRight(2));
		}

		[Test]
		public void Add_DuplicateRight_ThrowsAndKeepsStateUnchanged()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.Throws<ArgumentException>(
				() => map.Add("b", 1));

			Assert.AreEqual(1, map.Count);
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.IsFalse(map.HasLeft("b"));
		}

		[Test]
		public void TryAdd_HappyPath_ReturnsTrue()
		{
			var map = CreateMap();

			Assert.IsTrue(map.TryAdd("a", 1));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(1));
		}

		[Test]
		public void TryAdd_DuplicateLeft_ReturnsFalse_AndRightSideNotInserted()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.IsFalse(map.TryAdd("a", 2));

			// Atomicity: the right side must NOT have been inserted (D7).
			Assert.AreEqual(1, map.Count);
			Assert.AreEqual(1, map.GetRight("a"));
			Assert.IsFalse(map.HasRight(2));
		}

		[Test]
		public void TryAdd_DuplicateRight_ReturnsFalse_AndLeftSideNotInserted()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.IsFalse(map.TryAdd("b", 1));

			// Atomicity: the left side must NOT have been inserted (D7).
			Assert.AreEqual(1, map.Count);
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.IsFalse(map.HasLeft("b"));
		}
	}
}
