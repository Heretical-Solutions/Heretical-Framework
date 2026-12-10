using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Collections.Factories;

using HereticalSolutions.ObjectPools.Factories;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.Tests
{
	/// <summary>
	/// Thread-safety tests for the concurrent repository guard: parallel
	/// hammer on both backings keeps contents consistent; compound
	/// operations are atomic.
	/// </summary>
	[TestFixture]
	public class ConcurrentRepositoryTests
	{
		private static IEnumerable<TestCaseData> ConcurrentRepositoryCases()
		{
			var repositoryFactory = new RepositoryFactory(null);

			var concurrentFactory = new ConcurrentRepositoryFactory(
				repositoryFactory,
				new BPlusTreeRepositoryFactory(
					new CollectionFactory(
						new PoolCoreFactory(),
						null),
					null));

			yield return new TestCaseData(
				(Func<IRepository<string, int>>)(() =>
					concurrentFactory
						.BuildConcurrentDictionaryRepository<string, int>()))
				.SetName("ConcurrentDictionary: {m}");

			yield return new TestCaseData(
				(Func<IRepository<string, int>>)(() =>
					concurrentFactory
						.BuildConcurrentBPlusTreeRepository<string, int>()))
				.SetName("ConcurrentBPlusTree: {m}");
		}

		[TestCaseSource(nameof(ConcurrentRepositoryCases))]
		public void ParallelTryAddTryRemove_DisjointKeys_FinalStateConsistent(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			const int THREADS = 8;

			const int KEYS_PER_THREAD = 250;

			var addTasks = Enumerable
				.Range(0, THREADS)
				.Select(thread => Task.Run(() =>
				{
					for (int i = 0; i < KEYS_PER_THREAD; i++)
					{
						Assert.IsTrue(
							repository.TryAdd(
								$"thread{thread}-key{i}",
								thread * KEYS_PER_THREAD + i));
					}
				}))
				.ToArray();

			Task.WaitAll(addTasks);

			Assert.AreEqual(
				THREADS * KEYS_PER_THREAD,
				repository.Count);

			var removeTasks = Enumerable
				.Range(0, THREADS)
				.Select(thread => Task.Run(() =>
				{
					for (int i = 0; i < KEYS_PER_THREAD; i++)
					{
						Assert.IsTrue(
							repository.TryRemove(
								$"thread{thread}-key{i}"));
					}
				}))
				.ToArray();

			Task.WaitAll(removeTasks);

			Assert.AreEqual(0, repository.Count);
		}

		[TestCaseSource(nameof(ConcurrentRepositoryCases))]
		public void RacingTryAdd_SameKey_ExactlyOneSucceeds(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			const int RACERS = 16;

			int successCount = 0;

			var barrier = new Barrier(RACERS);

			var tasks = Enumerable
				.Range(0, RACERS)
				.Select(racer => Task.Run(() =>
				{
					barrier.SignalAndWait();

					if (repository.TryAdd("contended", racer))
					{
						Interlocked.Increment(ref successCount);
					}
				}))
				.ToArray();

			Task.WaitAll(tasks);

			Assert.AreEqual(
				1,
				successCount,
				"Exactly one racer may add the contended key");

			Assert.AreEqual(1, repository.Count);
		}

		[TestCaseSource(nameof(ConcurrentRepositoryCases))]
		public void ParallelReadWrite_KeepsContentsConsistent(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			const int KEYS = 500;

			for (int i = 0; i < KEYS; i++)
			{
				repository.Add($"key{i}", i);
			}

			const int THREADS = 8;

			var tasks = Enumerable
				.Range(0, THREADS)
				.Select(thread => Task.Run(() =>
				{
					for (int i = thread; i < KEYS; i += THREADS)
					{
						if (repository.TryGet($"key{i}", out var value))
						{
							Assert.AreEqual(i, value);
						}

						repository.AddOrUpdate($"key{i}", i);
					}
				}))
				.ToArray();

			Task.WaitAll(tasks);

			Assert.AreEqual(KEYS, repository.Count);

			for (int i = 0; i < KEYS; i++)
			{
				Assert.AreEqual(i, repository.Get($"key{i}"));
			}
		}

		[Test]
		public void ConcurrentInstanceRepository_ParallelRegistration_Consistent()
		{
			var repository = new ConcurrentRepositoryFactory(
				new RepositoryFactory(null),
				new BPlusTreeRepositoryFactory(
					new CollectionFactory(
						new PoolCoreFactory(),
						null),
					null))
				.BuildConcurrentDictionaryInstanceRepository();

			repository.Add<string>("hello");
			repository.Add<int>(42);

			const int THREADS = 8;

			var tasks = Enumerable
				.Range(0, THREADS)
				.Select(_ => Task.Run(() =>
				{
					for (int i = 0; i < 250; i++)
					{
						Assert.AreEqual("hello", repository.Get<string>());

						Assert.AreEqual(42, repository.Get<int>());

						repository.AddOrUpdate<string>("hello");
					}
				}))
				.ToArray();

			Task.WaitAll(tasks);

			Assert.AreEqual(2, repository.Count);
		}
	}
}
