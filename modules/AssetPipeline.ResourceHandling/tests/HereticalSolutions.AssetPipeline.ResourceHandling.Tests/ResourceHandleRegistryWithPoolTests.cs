using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.ResourceHandling;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.ResourceHandling.Tests
{
	/// <summary>
	/// Behavioural tests for the pooled resource-handle registry: pool-pop on
	/// allocation, pool-push and handle recycling on removal, and the preserved
	/// sentinel/unknown lookup semantics.
	/// </summary>
	[TestFixture]
	public class ResourceHandleRegistryWithPoolTests
	{
		private TestRepository<int, TestResource> repository;

		private Queue<int> freeHandles;

		private TestPool<TestResource> resourcePool;

		private TestLogger logger;

		private ResourceHandleRegistryWithPool<TestResource, int> registry;

		[SetUp]
		public void SetUp()
		{
			repository = new TestRepository<int, TestResource>();

			freeHandles = new Queue<int>();

			resourcePool = new TestPool<TestResource>();

			logger = new TestLogger();

			registry = new ResourceHandleRegistryWithPool<TestResource, int>(
				repository,
				freeHandles,
				lastAllocated => lastAllocated + 1,
				resourcePool,
				logger);
		}

		[Test]
		public void TryAllocate_PopsResourceFromPool()
		{
			TestResource pooled = new TestResource(11);

			resourcePool.Push(pooled);

			bool allocated = registry.TryAllocate(
				out int handle,
				out TestResource resource);

			Assert.IsTrue(allocated);

			Assert.AreSame(
				pooled,
				resource);

			Assert.AreEqual(
				0,
				resourcePool.Count);

			Assert.IsTrue(
				registry.Has(handle));
		}

		[Test]
		public void Remove_ReturnsResourceToPoolAndFreesHandle()
		{
			TestResource pooled = new TestResource(11);

			resourcePool.Push(pooled);

			registry.TryAllocate(
				out int handle,
				out _);

			registry.Remove(handle);

			Assert.AreEqual(
				0,
				repository.Count);

			Assert.AreEqual(
				1,
				resourcePool.Count);

			CollectionAssert.AreEqual(
				new[] { handle },
				freeHandles);

			registry.TryAllocate(
				out int reusedHandle,
				out TestResource reusedResource);

			Assert.AreEqual(
				handle,
				reusedHandle);

			Assert.AreSame(
				pooled,
				reusedResource);
		}

		[Test]
		public void TryRemove_ReturnsResourceToPoolAndFreesHandle()
		{
			TestResource pooled = new TestResource(11);

			resourcePool.Push(pooled);

			registry.TryAllocate(
				out int handle,
				out _);

			Assert.IsTrue(
				registry.TryRemove(handle));

			Assert.AreEqual(
				0,
				repository.Count);

			Assert.AreEqual(
				1,
				resourcePool.Count);

			CollectionAssert.AreEqual(
				new[] { handle },
				freeHandles);
		}

		[Test]
		public void Remove_IsNoOpForSentinelAndUnknownHandles()
		{
			registry.Remove(default);

			registry.Remove(999);

			Assert.AreEqual(
				0,
				repository.Count);

			Assert.AreEqual(
				0,
				freeHandles.Count);

			Assert.AreEqual(
				0,
				resourcePool.Count);
		}

		[Test]
		public void LookupSurface_PreservesSentinelAndUnknownSemantics()
		{
			TestResource pooled = new TestResource(11);

			resourcePool.Push(pooled);

			registry.TryAllocate(
				out int handle,
				out TestResource resource);

			Assert.IsTrue(
				registry.Has(handle));

			Assert.AreSame(
				resource,
				registry.Get(handle));

			Assert.IsNull(
				registry.Get(999));

			Assert.IsFalse(
				registry.TryGet(
					default,
					out TestResource sentinel));

			Assert.IsNull(sentinel);

			Assert.Catch<Exception>(
				() => registry.Get(default));
		}
	}
}