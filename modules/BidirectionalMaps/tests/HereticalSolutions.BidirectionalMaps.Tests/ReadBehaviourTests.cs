using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.BidirectionalMaps.Factories;

namespace HereticalSolutions.BidirectionalMaps.Tests
{
	[TestFixture]
	public class ReadBehaviourTests
	{
		private static IBidirectionalMap<string, int> CreateMap()
		{
			return new BidirectionalMapFactory(null)
				.BuildDictionaryBidirectionalMap<string, int>();
		}

		[Test]
		public void Has_OnEmptyMap_ReturnsFalse()
		{
			var map = CreateMap();

			Assert.IsFalse(map.HasLeft("a"));
			Assert.IsFalse(map.HasRight(1));
		}

		[Test]
		public void Has_AfterAdd_ReturnsTrueOnBothSides()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.IsTrue(map.HasLeft("a"));
			Assert.IsTrue(map.HasRight(1));

			Assert.IsFalse(map.HasLeft("b"));
			Assert.IsFalse(map.HasRight(2));
		}

		[Test]
		public void Get_ReturnsCounterpartInBothDirections()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(1));
		}

		[Test]
		public void Get_OnMissingKey_ThrowsKeyNotFoundException()
		{
			var map = CreateMap();

			Assert.Throws<KeyNotFoundException>(
				() => map.GetRight("missing"));

			Assert.Throws<KeyNotFoundException>(
				() => map.GetLeft(42));
		}

		[Test]
		public void TryGet_OnMissingKey_ReturnsFalseWithDefault()
		{
			var map = CreateMap();

			Assert.IsFalse(map.TryGetRight("missing", out var right));
			Assert.AreEqual(0, right);

			Assert.IsFalse(map.TryGetLeft(42, out var left));
			Assert.IsNull(left);
		}

		[Test]
		public void TryGet_OnPresentKey_ReturnsTrueWithValue()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.IsTrue(map.TryGetRight("a", out var right));
			Assert.AreEqual(1, right);

			Assert.IsTrue(map.TryGetLeft(1, out var left));
			Assert.AreEqual("a", left);
		}

		[Test]
		public void Count_ReflectsPairsAcrossMixedOperations()
		{
			var map = CreateMap();

			Assert.AreEqual(0, map.Count);

			map.Add("a", 1);
			map.Add("b", 2);

			Assert.AreEqual(2, map.Count);

			map.RemoveByLeft("a");

			Assert.AreEqual(1, map.Count);

			map.Clear();

			Assert.AreEqual(0, map.Count);
		}
	}
}
