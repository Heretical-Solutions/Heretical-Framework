using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.BidirectionalMaps.Factories;

namespace HereticalSolutions.BidirectionalMaps.Tests
{
	[TestFixture]
	public class UpdateTests
	{
		private static IBidirectionalMap<string, int> CreateMap()
		{
			return new BidirectionalMapFactory(null)
				.BuildDictionaryBidirectionalMap<string, int>();
		}

		[Test]
		public void UpdateByLeft_ReanchorsRight_AndRemovesStaleReverseEntry()
		{
			var map = CreateMap();

			map.Add("a", 1);

			map.UpdateByLeft("a", 2);

			Assert.AreEqual(2, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(2));

			Assert.IsFalse(
				map.HasRight(1),
				"The stale reverse entry must be removed");
		}

		[Test]
		public void UpdateByRight_ReanchorsLeft_AndRemovesStaleReverseEntry()
		{
			var map = CreateMap();

			map.Add("a", 1);

			map.UpdateByRight("b", 1);

			Assert.AreEqual("b", map.GetLeft(1));
			Assert.AreEqual(1, map.GetRight("b"));

			Assert.IsFalse(
				map.HasLeft("a"),
				"The stale reverse entry must be removed");
		}

		[Test]
		public void UpdateByLeft_OnMissingAnchor_ThrowsKeyNotFound()
		{
			var map = CreateMap();

			Assert.Throws<KeyNotFoundException>(
				() => map.UpdateByLeft("missing", 1));
		}

		[Test]
		public void UpdateByRight_OnMissingAnchor_ThrowsKeyNotFound()
		{
			var map = CreateMap();

			Assert.Throws<KeyNotFoundException>(
				() => map.UpdateByRight("a", 42));
		}

		[Test]
		public void UpdateByLeft_OntoRightMappedToOtherLeft_Throws_NoStateChange()
		{
			var map = CreateMap();

			map.Add("a", 1);
			map.Add("b", 2);

			// D12: the V1 corruption path — must throw BEFORE any mutation.
			Assert.Throws<ArgumentException>(
				() => map.UpdateByLeft("a", 2));

			Assert.AreEqual(2, map.Count);
			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(2, map.GetRight("b"));
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual("b", map.GetLeft(2));
		}

		[Test]
		public void UpdateByRight_OntoLeftMappedToOtherRight_Throws_NoStateChange()
		{
			var map = CreateMap();

			map.Add("a", 1);
			map.Add("b", 2);

			// D12: the V1 corruption path — must throw BEFORE any mutation.
			Assert.Throws<ArgumentException>(
				() => map.UpdateByRight("b", 1));

			Assert.AreEqual(2, map.Count);
			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(2, map.GetRight("b"));
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual("b", map.GetLeft(2));
		}

		[Test]
		public void Update_OntoOwnCurrentValues_IsNoOpSuccess()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.DoesNotThrow(() => map.UpdateByLeft("a", 1));
			Assert.DoesNotThrow(() => map.UpdateByRight("a", 1));

			Assert.AreEqual(1, map.Count);
			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(1));
		}

		[Test]
		public void TryUpdateByLeft_OnMissingAnchor_ReturnsFalse()
		{
			var map = CreateMap();

			Assert.IsFalse(map.TryUpdateByLeft("missing", 1));
		}

		[Test]
		public void TryUpdateByLeft_OnConflict_ReturnsFalse_NoStateChange()
		{
			var map = CreateMap();

			map.Add("a", 1);
			map.Add("b", 2);

			Assert.IsFalse(map.TryUpdateByLeft("a", 2));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(2, map.GetRight("b"));
		}

		[Test]
		public void TryUpdateByRight_OnMissingAnchor_ReturnsFalse()
		{
			var map = CreateMap();

			Assert.IsFalse(map.TryUpdateByRight("a", 42));
		}

		[Test]
		public void TryUpdateByRight_OnConflict_ReturnsFalse_NoStateChange()
		{
			var map = CreateMap();

			map.Add("a", 1);
			map.Add("b", 2);

			Assert.IsFalse(map.TryUpdateByRight("b", 1));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(2, map.GetRight("b"));
		}

		[Test]
		public void TryUpdateByLeft_HappyPath_ReturnsTrue()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.IsTrue(map.TryUpdateByLeft("a", 2));

			Assert.AreEqual(2, map.GetRight("a"));
			Assert.IsFalse(map.HasRight(1));
		}

		[Test]
		public void TryUpdateByRight_HappyPath_ReturnsTrue()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.IsTrue(map.TryUpdateByRight("b", 1));

			Assert.AreEqual("b", map.GetLeft(1));
			Assert.IsFalse(map.HasLeft("a"));
		}

		[Test]
		public void AddOrUpdateByLeft_AddsWhenAnchorMissing_UpdatesWhenPresent()
		{
			var map = CreateMap();

			map.AddOrUpdateByLeft("a", 1);

			Assert.AreEqual(1, map.GetRight("a"));

			map.AddOrUpdateByLeft("a", 2);

			Assert.AreEqual(2, map.GetRight("a"));
			Assert.IsFalse(map.HasRight(1));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void AddOrUpdateByRight_AddsWhenAnchorMissing_UpdatesWhenPresent()
		{
			var map = CreateMap();

			map.AddOrUpdateByRight("a", 1);

			Assert.AreEqual("a", map.GetLeft(1));

			map.AddOrUpdateByRight("b", 1);

			Assert.AreEqual("b", map.GetLeft(1));
			Assert.IsFalse(map.HasLeft("a"));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void AddOrUpdateByLeft_RespectingOtherSideUniqueness_Throws_NoStateChange()
		{
			var map = CreateMap();

			map.Add("a", 1);
			map.Add("b", 2);

			// Update path: right 2 belongs to "b".
			Assert.Throws<ArgumentException>(
				() => map.AddOrUpdateByLeft("a", 2));

			// Add path: right 2 already taken.
			Assert.Throws<ArgumentException>(
				() => map.AddOrUpdateByLeft("c", 2));

			Assert.AreEqual(2, map.Count);
			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(2, map.GetRight("b"));
			Assert.IsFalse(map.HasLeft("c"));
		}

		[Test]
		public void AddOrUpdateByRight_RespectingOtherSideUniqueness_Throws_NoStateChange()
		{
			var map = CreateMap();

			map.Add("a", 1);
			map.Add("b", 2);

			// Update path: left "b" belongs to 2.
			Assert.Throws<ArgumentException>(
				() => map.AddOrUpdateByRight("b", 1));

			// Add path: left "b" already taken.
			Assert.Throws<ArgumentException>(
				() => map.AddOrUpdateByRight("b", 3));

			Assert.AreEqual(2, map.Count);
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual("b", map.GetLeft(2));
			Assert.IsFalse(map.HasRight(3));
		}
	}
}
