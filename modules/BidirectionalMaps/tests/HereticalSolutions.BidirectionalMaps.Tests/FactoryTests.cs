using System;

using NUnit.Framework;

using HereticalSolutions.BidirectionalMaps.Factories;

namespace HereticalSolutions.BidirectionalMaps.Tests
{
	[TestFixture]
	public class FactoryTests
	{
		[Test]
		public void Factory_ReturnsNonNullInterfaceTypedMap()
		{
			IBidirectionalMap<string, int> map =
				new BidirectionalMapFactory(null)
					.BuildDictionaryBidirectionalMap<string, int>();

			Assert.IsNotNull(map);

			map.Add("a", 1);

			Assert.AreEqual(1, map.GetRight("a"));
		}

		[Test]
		public void ComparerOverload_CustomComparersRespectedOnBothSides()
		{
			var map = new BidirectionalMapFactory(null)
				.BuildDictionaryBidirectionalMap<string, string>(
					StringComparer.OrdinalIgnoreCase,
					StringComparer.OrdinalIgnoreCase);

			map.Add("Alpha", "Beta");

			Assert.IsTrue(map.HasLeft("ALPHA"));
			Assert.IsTrue(map.HasRight("beta"));

			Assert.AreEqual("Beta", map.GetRight("alpha"));
			Assert.AreEqual("Alpha", map.GetLeft("BETA"));

			// The comparer defines "duplicate" for validation as well.
			Assert.IsFalse(map.TryAdd("ALPHA", "Gamma"));
			Assert.IsFalse(map.TryAdd("Gamma", "BETA"));
		}

		[Test]
		public void TwoFactoryBuiltMaps_AreIndependent()
		{
			var factory = new BidirectionalMapFactory(null);

			var first = factory
				.BuildDictionaryBidirectionalMap<string, int>();

			var second = factory
				.BuildDictionaryBidirectionalMap<string, int>();

			first.Add("a", 1);

			Assert.AreEqual(1, first.Count);
			Assert.AreEqual(0, second.Count);
			Assert.IsFalse(second.HasLeft("a"));
		}
	}
}
