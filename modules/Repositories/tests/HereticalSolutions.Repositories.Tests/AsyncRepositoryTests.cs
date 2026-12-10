using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Collections.Factories;

using HereticalSolutions.ObjectPools.Factories;

using HereticalSolutions.Repositories.Async;
using HereticalSolutions.Repositories.Async.Factories;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.Tests
{
	[TestFixture]
	public class AsyncRepositoryTests
	{
		private static IAsyncRepositoryFactory CreateFactory()
		{
			return new AsyncRepositoryFactory(
				new RepositoryFactory(null),
				new BPlusTreeRepositoryFactory(
					new CollectionFactory(
						new PoolCoreFactory(),
						null),
					null));
		}

		private static IEnumerable<TestCaseData> AsyncRepositoryCases()
		{
			yield return new TestCaseData(
				(Func<Task<IAsyncRepository<string, int>>>)(() =>
					CreateFactory()
						.BuildAsyncDictionaryRepository<string, int>()))
				.SetName("AsyncDictionary: {m}");

			yield return new TestCaseData(
				(Func<Task<IAsyncRepository<string, int>>>)(() =>
					CreateFactory()
						.BuildAsyncBPlusTreeRepository<string, int>()))
				.SetName("AsyncBPlusTree: {m}");
		}

		[TestCaseSource(nameof(AsyncRepositoryCases))]
		public async Task CrudRoundTrip(
			Func<Task<IAsyncRepository<string, int>>> repositoryFactory)
		{
			var repository = await repositoryFactory();

			await repository.AddAsync("a", 1);

			Assert.IsTrue(await repository.HasAsync("a"));

			Assert.AreEqual(1, await repository.GetAsync("a"));

			var (found, value) = await repository.TryGetAsync("a");

			Assert.IsTrue(found);
			Assert.AreEqual(1, value);

			var (foundMissing, _) = await repository.TryGetAsync("zzz");

			Assert.IsFalse(foundMissing);

			await repository.UpdateAsync("a", 2);

			Assert.AreEqual(2, await repository.GetAsync("a"));

			await repository.AddOrUpdateAsync("b", 3);

			Assert.AreEqual(2, await repository.GetCountAsync());

			Assert.IsTrue(await repository.TryRemoveAsync("a"));

			Assert.IsFalse(await repository.HasAsync("a"));

			await repository.ClearAsync();

			Assert.AreEqual(0, await repository.GetCountAsync());
		}

		[TestCaseSource(nameof(AsyncRepositoryCases))]
		public async Task ExceptionContracts_MirrorTheSyncRepository(
			Func<Task<IAsyncRepository<string, int>>> repositoryFactory)
		{
			var repository = await repositoryFactory();

			await repository.AddAsync("a", 1);

			Assert.ThrowsAsync<ArgumentException>(
				async () => await repository.AddAsync("a", 2));

			Assert.IsFalse(await repository.TryAddAsync("a", 2));

			Assert.ThrowsAsync<KeyNotFoundException>(
				async () => await repository.GetAsync("missing"));

			Assert.ThrowsAsync<KeyNotFoundException>(
				async () => await repository.UpdateAsync("missing", 1));

			Assert.ThrowsAsync<KeyNotFoundException>(
				async () => await repository.RemoveAsync("missing"));
		}

		[TestCaseSource(nameof(AsyncRepositoryCases))]
		public async Task Snapshots_ReflectContentsAtCallTime(
			Func<Task<IAsyncRepository<string, int>>> repositoryFactory)
		{
			var repository = await repositoryFactory();

			await repository.AddAsync("a", 1);
			await repository.AddAsync("b", 2);

			var keys = await repository.GetKeysAsync();

			CollectionAssert.AreEquivalent(
				new[] { "a", "b" },
				keys);

			var values = await repository.GetValuesAsync();

			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				values);

			// Snapshot semantics: later mutations do not affect them.
			await repository.ClearAsync();

			Assert.AreEqual(2, keys.Length);
			Assert.AreEqual(2, values.Length);
		}

		[TestCaseSource(nameof(AsyncRepositoryCases))]
		public async Task Cancellation_PreCancelledToken_Throws(
			Func<Task<IAsyncRepository<string, int>>> repositoryFactory)
		{
			var repository = await repositoryFactory();

			var cancelled = new CancellationToken(canceled: true);

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await repository.AddAsync("a", 1, cancelled));

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await repository.HasAsync("a", cancelled));

			Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(),
				async () => await repository.GetKeysAsync(cancelled));
		}

		[Test]
		public async Task AsyncInstanceRepository_RoundTrip()
		{
			IAsyncInstanceRepository repository =
				await CreateFactory()
					.BuildAsyncDictionaryInstanceRepository();

			await repository.AddAsync<string>("hello");
			await repository.AddAsync(typeof(int), 42);

			Assert.IsTrue(await repository.HasAsync<string>());
			Assert.IsTrue(await repository.HasAsync(typeof(int)));

			Assert.AreEqual("hello", await repository.GetAsync<string>());
			Assert.AreEqual(42, await repository.GetAsync(typeof(int)));

			var (found, value) = await repository.TryGetAsync<int>();

			Assert.IsTrue(found);
			Assert.AreEqual(42, value);

			Assert.ThrowsAsync<ArgumentException>(
				async () => await repository.AddAsync<string>("again"));

			Assert.AreEqual(2, await repository.GetCountAsync());

			Assert.IsTrue(await repository.TryRemoveAsync<string>());

			Assert.AreEqual(1, await repository.GetCountAsync());
		}
	}
}
