using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

// Aliases required: the enclosing HereticalSolutions.Bags namespace
// chain resolves the V1 HereticalSolutions.Bags.IAsyncBag first.
using IAsyncBagFactory = HereticalSolutions.Bags.Async.Factories.IAsyncBagFactory;
using AsyncBagFactory = HereticalSolutions.Bags.Async.Factories.AsyncBagFactory;

using HereticalSolutions.Bags.Factories;

namespace HereticalSolutions.Bags.Tests
{
	[TestFixture]
	public class AsyncBagTests
	{
		private static IAsyncBagFactory CreateFactory()
		{
			return new AsyncBagFactory(
				new BagFactory(),
				new NonAllocBagFactory());
		}

		[Test]
		public async Task PushPeekPop_RoundTrip()
		{
			HereticalSolutions.Bags.Async.IAsyncBag<string> bag = await CreateFactory()
				.BuildAsyncLinkedListBag<string>();

			Assert.IsTrue(await bag.PushAsync("a"));
			Assert.IsTrue(await bag.PushAsync("b"));

			Assert.AreEqual(2, await bag.GetCountAsync());

			var (peeked, instance) = await bag.PeekAsync();

			Assert.IsTrue(peeked);
			Assert.IsNotNull(instance);

			Assert.IsTrue(await bag.PopAsync("a"));
			Assert.IsFalse(await bag.PopAsync("zzz"));

			Assert.AreEqual(1, await bag.GetCountAsync());

			await bag.ClearAsync();

			Assert.AreEqual(0, await bag.GetCountAsync());

			var (peekedAfterClear, _) = await bag.PeekAsync();

			Assert.IsFalse(peekedAfterClear);
		}

		[Test]
		public async Task GetAllAsync_ReturnsSnapshot()
		{
			HereticalSolutions.Bags.Async.IAsyncBag<string> bag = await CreateFactory()
				.BuildAsyncNonAllocLinkedListBag<string>();

			await bag.PushAsync("a");
			await bag.PushAsync("b");

			var snapshot = await bag.GetAllAsync();

			CollectionAssert.AreEquivalent(
				new[] { "a", "b" },
				snapshot);

			// Snapshot semantics: later mutations do not affect it.
			await bag.ClearAsync();

			Assert.AreEqual(2, snapshot.Length);
		}

		[Test]
		public async Task Cancellation_PreCancelledToken_Throws()
		{
			HereticalSolutions.Bags.Async.IAsyncBag<string> bag = await CreateFactory()
				.BuildAsyncLinkedListBag<string>();

			var cancelled = new CancellationToken(canceled: true);

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await bag.PushAsync("a", cancelled));

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await bag.PopAsync("a", cancelled));

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await bag.PeekAsync(cancelled));

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await bag.GetCountAsync(cancelled));

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await bag.GetAllAsync(cancelled));

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await bag.ClearAsync(cancelled));
		}
	}
}
