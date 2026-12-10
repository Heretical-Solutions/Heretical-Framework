using System;

using NUnit.Framework;

using HereticalSolutions.BidirectionalMaps.Factories;

using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Stateful;

namespace HereticalSolutions.BidirectionalMaps.Tests
{
	[TestFixture]
	public class LifetimeAndCloneTests
	{
		private class CleanuppableStub : ICleanuppable
		{
			public bool CleanedUp;

			public void Cleanup()
			{
				CleanedUp = true;
			}
		}

		private class DisposableStub : IDisposable
		{
			public bool Disposed;

			public void Dispose()
			{
				Disposed = true;
			}
		}

		private static IBidirectionalMap<string, int> CreateMap()
		{
			return new BidirectionalMapFactory(null)
				.BuildDictionaryBidirectionalMap<string, int>();
		}

		[Test]
		public void Clone_ProducesIndependentCopyWithEqualContents()
		{
			var map = CreateMap();

			map.Add("a", 1);
			map.Add("b", 2);

			var clone = ((IGenericClonable<IBidirectionalMap<string, int>>)map)
				.Clone();

			// Contents equal at clone time.
			Assert.AreEqual(2, clone.Count);
			Assert.AreEqual(1, clone.GetRight("a"));
			Assert.AreEqual(2, clone.GetRight("b"));

			// Mutating the clone does not affect the source.
			clone.Add("c", 3);
			clone.RemoveByLeft("a");

			Assert.AreEqual(2, map.Count);
			Assert.IsTrue(map.HasLeft("a"));
			Assert.IsFalse(map.HasRight(3));

			// Mutating the source does not affect the clone.
			map.UpdateByLeft("b", 42);

			Assert.AreEqual(2, clone.GetRight("b"));
		}

		[Test]
		public void Cleanup_CascadesIntoCleanuppableValues_AndClears()
		{
			var factory = new BidirectionalMapFactory(null);

			var map = factory
				.BuildDictionaryBidirectionalMap<CleanuppableStub, CleanuppableStub>();

			var left = new CleanuppableStub();
			var right = new CleanuppableStub();

			map.Add(left, right);
			map.Add(new CleanuppableStub(), new CleanuppableStub());

			map.Cleanup();

			Assert.IsTrue(left.CleanedUp);
			Assert.IsTrue(right.CleanedUp);

			Assert.AreEqual(0, map.Count);
		}

		[Test]
		public void Dispose_CascadesIntoDisposableValues_AndClears()
		{
			var factory = new BidirectionalMapFactory(null);

			var map = factory
				.BuildDictionaryBidirectionalMap<DisposableStub, DisposableStub>();

			var left = new DisposableStub();
			var right = new DisposableStub();

			map.Add(left, right);
			map.Add(new DisposableStub(), new DisposableStub());

			map.Dispose();

			Assert.IsTrue(left.Disposed);
			Assert.IsTrue(right.Disposed);

			Assert.AreEqual(0, map.Count);
		}

		[Test]
		public void Cleanup_PlainValues_AreSimplyDropped()
		{
			var map = CreateMap();

			map.Add("a", 1);

			Assert.DoesNotThrow(() => map.Cleanup());

			Assert.AreEqual(0, map.Count);
		}
	}
}
