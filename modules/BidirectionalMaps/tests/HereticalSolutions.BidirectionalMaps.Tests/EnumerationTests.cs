using System.Linq;

using NUnit.Framework;

using HereticalSolutions.BidirectionalMaps.Factories;

namespace HereticalSolutions.BidirectionalMaps.Tests
{
	[TestFixture]
	public class EnumerationTests
	{
		private static IBidirectionalMap<string, int> CreateMap()
		{
			return new BidirectionalMapFactory(null)
				.BuildDictionaryBidirectionalMap<string, int>();
		}

		[Test]
		public void Pairs_YieldsExactlyInsertedPairs()
		{
			var map = CreateMap();

			map.Add("a", 1);
			map.Add("b", 2);

			var pairs = map.Pairs
				.Select(pair => (pair.Key, pair.Value))
				.ToArray();

			CollectionAssert.AreEquivalent(
				new[] { ("a", 1), ("b", 2) },
				pairs);
		}

		[Test]
		public void LeftAndRightValues_YieldExactlyPerSideValues()
		{
			var map = CreateMap();

			map.Add("a", 1);
			map.Add("b", 2);

			CollectionAssert.AreEquivalent(
				new[] { "a", "b" },
				map.LeftValues.ToArray());

			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				map.RightValues.ToArray());
		}

		[Test]
		public void Enumeration_IsLive_ReflectsStateAtEnumerationTime()
		{
			var map = CreateMap();

			map.Add("a", 1);
			map.Add("b", 2);

			map.RemoveByLeft("a");

			CollectionAssert.AreEquivalent(
				new[] { "b" },
				map.LeftValues.ToArray());
		}
	}
}
