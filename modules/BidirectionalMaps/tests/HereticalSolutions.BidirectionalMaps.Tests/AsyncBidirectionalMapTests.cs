using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.BidirectionalMaps.Async;
using HereticalSolutions.BidirectionalMaps.Async.Factories;

using HereticalSolutions.BidirectionalMaps.Factories;

namespace HereticalSolutions.BidirectionalMaps.Tests
{
	[TestFixture]
	public class AsyncBidirectionalMapTests
	{
		private static IAsyncBidirectionalMapFactory CreateFactory()
		{
			return new AsyncBidirectionalMapFactory(
				new BidirectionalMapFactory(null));
		}

		[Test]
		public async Task CrudRoundTrip_BothDirections()
		{
			IAsyncBidirectionalMap<string, int> map =
				await CreateFactory()
					.BuildAsyncDictionaryBidirectionalMap<string, int>();

			await map.AddAsync("a", 1);

			Assert.IsTrue(await map.HasLeftAsync("a"));
			Assert.IsTrue(await map.HasRightAsync(1));

			Assert.AreEqual(1, await map.GetRightAsync("a"));
			Assert.AreEqual("a", await map.GetLeftAsync(1));

			var (foundRight, right) = await map.TryGetRightAsync("a");

			Assert.IsTrue(foundRight);
			Assert.AreEqual(1, right);

			var (foundMissing, _) = await map.TryGetLeftAsync(42);

			Assert.IsFalse(foundMissing);

			await map.UpdateByLeftAsync("a", 2);

			Assert.IsFalse(await map.HasRightAsync(1));
			Assert.AreEqual("a", await map.GetLeftAsync(2));

			await map.AddOrUpdateByRightAsync("b", 2);

			Assert.AreEqual(2, await map.GetRightAsync("b"));
			Assert.IsFalse(await map.HasLeftAsync("a"));

			Assert.IsTrue(await map.TryRemoveByLeftAsync("b"));

			Assert.AreEqual(0, await map.GetCountAsync());

			await map.AddAsync("x", 9);

			await map.ClearAsync();

			Assert.AreEqual(0, await map.GetCountAsync());
		}

		[Test]
		public async Task Snapshots_ReflectContentsAtCallTime()
		{
			IAsyncBidirectionalMap<string, int> map =
				await CreateFactory()
					.BuildAsyncDictionaryBidirectionalMap<string, int>();

			await map.AddAsync("a", 1);
			await map.AddAsync("b", 2);

			var pairs = await map.GetPairsAsync();

			Assert.AreEqual(2, pairs.Length);

			var leftValues = await map.GetLeftValuesAsync();

			CollectionAssert.AreEquivalent(
				new[] { "a", "b" },
				leftValues);

			var rightValues = await map.GetRightValuesAsync();

			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				rightValues);

			// Snapshot semantics: later mutations do not affect them.
			await map.ClearAsync();

			Assert.AreEqual(2, pairs.Length);
			Assert.AreEqual(2, leftValues.Length);
		}

		[Test]
		public async Task ExceptionContracts_MirrorTheSyncMap()
		{
			IAsyncBidirectionalMap<string, int> map =
				await CreateFactory()
					.BuildAsyncDictionaryBidirectionalMap<string, int>();

			await map.AddAsync("a", 1);

			Assert.ThrowsAsync<ArgumentException>(
				async () => await map.AddAsync("a", 2));

			Assert.ThrowsAsync<ArgumentException>(
				async () => await map.AddAsync("b", 1));

			Assert.ThrowsAsync<KeyNotFoundException>(
				async () => await map.GetRightAsync("missing"));

			Assert.ThrowsAsync<KeyNotFoundException>(
				async () => await map.RemoveByLeftAsync("missing"));

			Assert.IsFalse(await map.TryAddAsync("a", 2));
		}

		[Test]
		public async Task Cancellation_PreCancelledToken_Throws()
		{
			IAsyncBidirectionalMap<string, int> map =
				await CreateFactory()
					.BuildAsyncDictionaryBidirectionalMap<string, int>();

			var cancelled = new CancellationToken(canceled: true);

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await map.AddAsync("a", 1, cancelled));

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await map.HasLeftAsync("a", cancelled));

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await map.GetPairsAsync(cancelled));
		}
	}
}
