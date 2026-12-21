using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.AssetPipeline.ResourceHandling;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.ResourceHandling.Tests
{
	/// <summary>
	/// Behavioural tests for the semaphore-guarded concurrent pooled registry:
	/// unique handle/resource issuance under parallel allocation, consistent
	/// snapshots, and the preserved removal/lookup semantics.
	/// </summary>
	[TestFixture]
	public class ConcurrentResourceHandleRegistryWithPoolTests
	{
		private const int WorkerCount = 4;

		private const int OperationsPerWorker = 25;

		private TestRepository<int, TestResource> repository;

		private Queue<int> freeHandles;

		private TestPool<TestResource> resourcePool;

		private TestLogger logger;

		private SemaphoreSlim semaphore;

		private int nextResourceId;

		private ConcurrentResourceHandleRegistryWithPool<TestResource, int> registry;

		[SetUp]
		public void SetUp()
		{
			repository = new TestRepository<int, TestResource>();

			freeHandles = new Queue<int>();

			resourcePool = new TestPool<TestResource>();

			logger = new TestLogger();

			semaphore = new SemaphoreSlim(1, 1);

			nextResourceId = 100;

			registry = new ConcurrentResourceHandleRegistryWithPool<TestResource, int>(
				repository,
				freeHandles,
				lastAllocated => lastAllocated + 1,
				resourcePool,
				semaphore,
				logger);
		}

		[Test]
		public void TryAllocate_UnderConcurrency_ProducesUniqueHandlesAndResources()
		{
			int total = WorkerCount * OperationsPerWorker;

			for (int i = 0; i < total; i++)
			{
				resourcePool.Push(
					new TestResource(nextResourceId++));
			}

			ConcurrentBag<int> handles = new ConcurrentBag<int>();

			ConcurrentBag<TestResource> resources = new ConcurrentBag<TestResource>();

			Parallel.For(
				0,
				WorkerCount,
				worker =>
				{
					for (int i = 0; i < OperationsPerWorker; i++)
					{
						registry.TryAllocate(
							out int handle,
							out TestResource resource);

						handles.Add(handle);

						resources.Add(resource);
					}
				});

			Assert.AreEqual(
				total,
				handles.Count);

			Assert.AreEqual(
				total,
				handles.Distinct().Count());

			Assert.AreEqual(
				total,
				resources.Distinct().Count());

			Assert.AreEqual(
				total,
				repository.Count);

			Assert.AreEqual(
				0,
				resourcePool.Count);

			Assert.AreEqual(
				0,
				freeHandles.Count);
		}

		[Test]
		public void TryRemove_UnderConcurrency_ReturnsEveryResourceAndHandle()
		{
			int total = WorkerCount * OperationsPerWorker;

			for (int i = 0; i < total; i++)
			{
				resourcePool.Push(
					new TestResource(nextResourceId++));
			}

			int[] handles = new int[total];

			for (int i = 0; i < total; i++)
			{
				registry.TryAllocate(
					out int handle,
					out TestResource resource);

				handles[i] = handle;
			}

			ConcurrentBag<bool> results = new ConcurrentBag<bool>();

			Parallel.For(
				0,
				total,
				i =>
				{
					results.Add(
						registry.TryRemove(handles[i]));
				});

			Assert.AreEqual(
				total,
				results.Count);

			Assert.IsTrue(
				results.All(result => result));

			Assert.AreEqual(
				0,
				repository.Count);

			Assert.AreEqual(
				total,
				resourcePool.Count);

			Assert.AreEqual(
				total,
				freeHandles.Count);
		}

		[Test]
		public void MixedOperations_UnderConcurrency_KeepRegistryConsistent()
		{
			int total = WorkerCount * OperationsPerWorker;

			for (int i = 0; i < total; i++)
			{
				resourcePool.Push(
					new TestResource(nextResourceId++));
			}

			Parallel.For(
				0,
				WorkerCount,
				worker =>
				{
					List<int> localHandles = new List<int>();

					for (int i = 0; i < OperationsPerWorker; i++)
					{
						registry.TryAllocate(
							out int handle,
							out TestResource resource);

						localHandles.Add(handle);

						registry.Has(handle);

						registry.TryGet(
							handle,
							out TestResource fetched);

						foreach (int snapshotHandle in registry.AllHandles)
						{
							registry.Has(snapshotHandle);
						}
					}

					foreach (int handle in localHandles)
					{
						registry.TryRemove(handle);
					}
				});

			Assert.AreEqual(
				0,
				repository.Count);

			Assert.AreEqual(
				total,
				resourcePool.Count);

			// The free-handle queue count is interleaving-dependent here:
			// handles freed by an earlier worker are dequeued as reuse
			// candidates while later workers are still allocating, so the
			// deterministic recycling counts are pinned by the
			// allocate-then-remove test instead.
		}

		[Test]
		public void EnumerationSurfaces_AreConsistentAfterConcurrentAllocations()
		{
			int total = WorkerCount * OperationsPerWorker;

			for (int i = 0; i < total; i++)
			{
				resourcePool.Push(
					new TestResource(nextResourceId++));
			}

			Parallel.ForEach(
				Enumerable.Range(0, WorkerCount),
				worker =>
				{
					for (int i = 0; i < OperationsPerWorker; i++)
					{
						registry.TryAllocate(
							out int handle,
							out TestResource resource);
					}
				});

			CollectionAssert.AreEquivalent(
				Enumerable.Range(1, total),
				registry.AllHandles);

			Assert.AreEqual(
				total,
				registry.AllResources.Distinct().Count());
		}

		[Test]
		public void Get_ThrowsForUninitializedHandle()
		{
			Exception exception = Assert.Catch<Exception>(
				() => registry.Get(default));

			StringAssert.Contains(
				"INVALID HANDLE",
				exception.Message);
		}

		[Test]
		public void TryRemove_PinsPreservedSourceReturnSemantics()
		{
			// Preserved source behaviour: the concurrent variant reports
			// success for a non-sentinel handle that is absent from the
			// repository, and false only for the sentinel handle.
			Assert.IsTrue(
				registry.TryRemove(999));

			Assert.IsFalse(
				registry.TryRemove(default));

			Assert.AreEqual(
				0,
				freeHandles.Count);

			Assert.AreEqual(
				0,
				repository.Count);
		}
	}
}