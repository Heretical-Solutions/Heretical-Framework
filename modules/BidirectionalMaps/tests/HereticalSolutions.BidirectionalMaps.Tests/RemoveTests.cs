using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.BidirectionalMaps.Factories;

namespace HereticalSolutions.BidirectionalMaps.Tests
{
	[TestFixture]
	public class RemoveTests
	{
		private static IBidirectionalMap<string, int> CreateMap()
		{
			return new BidirectionalMapFactory(null)
				.BuildDictionaryBidirectionalMap<string, int>();
		}

		[Test]
		public void RemoveByLeft_RemovesBothDirections()
		{
			var map = CreateMap();

			map.Add("a", 1);

			map.RemoveByLeft("a");

			Assert.IsFalse(map.HasLeft("a"));
			Assert.IsFalse(map.HasRight(1));
			Assert.AreEqual(0, map.Count);
		}

		[Test]
		public void RemoveByRight_RemovesBothDirections()
		{
			var map = CreateMap();

			map.Add("a", 1);

			map.RemoveByRight(1);

			Assert.IsFalse(map.HasLeft("a"));
			Assert.IsFalse(map.HasRight(1));
			Assert.AreEqual(0, map.Count);
		}

		[Test]
		public void RemoveByLeft_OnMissingAnchor_ThrowsKeyNotFound()
		{
			var map = CreateMap();

			Assert.Throws<KeyNotFoundException>(
				() => map.RemoveByLeft("missing"));
		}

		[Test]
		public void RemoveByRight_OnMissingAnchor_ThrowsKeyNotFound()
		{
			var map = CreateMap();

			Assert.Throws<KeyNotFoundException>(
				() => map.RemoveByRight(42));
		}

		[Test]
		public void TryRemoveByLeft_OnMissingAnchor_ReturnsFalse()
		{
			var map = CreateMap();

			Assert.IsFalse(map.TryRemoveByLeft("missing"));
		}

		[Test]
		public void TryRemoveByRight_OnMissingAnchor_ReturnsFalse()
		{
			var map = CreateMap();

			Assert.IsFalse(map.TryRemoveByRight(42));
		}

		[Test]
		public void TryRemove_HappyPath_ReturnsTrue()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.IsTrue(map.TryRemoveByLeft("a"));
			Assert.AreEqual(0, map.Count);

			map.Add("b", 2);

			Assert.IsTrue(map.TryRemoveByRight(2));
			Assert.AreEqual(0, map.Count);
		}

		[Test]
		public void Clear_EmptiesBothDirections()
		{
			var map = CreateMap();

			map.Add("a", 1);
			map.Add("b", 2);

			map.Clear();

			Assert.AreEqual(0, map.Count);
			Assert.IsFalse(map.HasLeft("a"));
			Assert.IsFalse(map.HasRight(1));
			Assert.IsFalse(map.HasLeft("b"));
			Assert.IsFalse(map.HasRight(2));
		}
	}
}
