using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.ResourceHandling;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.ResourceHandling.Tests
{
	/// <summary>
	/// Behavioural tests for the base resource-handle registry: fresh-handle
	/// allocation, free-handle recycling, sentinel rejection, and the
	/// repository-backed enumeration surfaces.
	/// </summary>
	[TestFixture]
	public class ResourceHandleRegistryTests
	{
		private TestRepository<int, TestResource> repository;

		private Queue<int> freeHandles;

		private TestLogger logger;

		private int nextResourceId;

		private ResourceHandleRegistry<TestResource, int> registry;

		[SetUp]
		public void SetUp()
		{
			repository = new TestRepository<int, TestResource>();

			freeHandles = new Queue<int>();

			logger = new TestLogger();

			nextResourceId = 100;

			registry = new ResourceHandleRegistry<TestResource, int>(
				repository,
				freeHandles,
				lastAllocated => lastAllocated + 1,
				() => new TestResource(nextResourceId++),
				logger);
		}

		[Test]
		public void TryAllocate_StoresResourceUnderFreshHandle()
		{
			bool allocated = registry.TryAllocate(
				out int handle,
				out TestResource resource);

			Assert.IsTrue(allocated);

			Assert.AreNotEqual(
				0,
				handle);

			Assert.IsNotNull(resource);

			Assert.AreEqual(
				100,
				resource.Id);

			Assert.IsTrue(
				registry.Has(handle));

			CollectionAssert.AreEquivalent(
				new[] { handle },
				registry.AllHandles);

			CollectionAssert.AreEquivalent(
				new[] { resource },
				registry.AllResources);

			CollectionAssert.AreEqual(
				new[] { $"ALLOCATED RESOURCE, HANDLE: {handle}" },
				logger.Messages);
		}

		[Test]
		public void TryAllocate_ReusesFreedHandleBeforeGrowing()
		{
			registry.TryAllocate(
				out int first,
				out TestResource firstResource);

			registry.TryAllocate(
				out int second,
				out _);

			Assert.AreNotEqual(
				first,
				second);

			registry.Remove(first);

			Assert.IsFalse(
				registry.Has(first));

			Assert.IsTrue(
				registry.Has(second));

			registry.TryAllocate(
				out int reused,
				out TestResource reusedResource);

			Assert.AreEqual(
				first,
				reused);

			Assert.AreNotSame(
				firstResource,
				reusedResource);

			Assert.AreEqual(
				2,
				repository.Count);
		}

		[Test]
		public void Has_RejectsUninitializedHandle()
		{
			registry.TryAllocate(
				out int handle,
				out _);

			Assert.IsFalse(
				registry.Has(default));

			Assert.IsTrue(
				registry.Has(handle));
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
		public void Get_ReturnsNullForUnknownHandle()
		{
			Assert.IsNull(
				registry.Get(999));
		}

		[Test]
		public void TryGet_ReturnsFalseForSentinelAndUnknownHandles()
		{
			Assert.IsFalse(
				registry.TryGet(
					default,
					out TestResource sentinel));

			Assert.IsNull(sentinel);

			Assert.IsFalse(
				registry.TryGet(
					999,
					out TestResource unknown));

			Assert.IsNull(unknown);
		}

		[Test]
		public void TryGet_ReturnsAllocatedResource()
		{
			registry.TryAllocate(
				out int handle,
				out TestResource resource);

			Assert.IsTrue(
				registry.TryGet(
					handle,
					out TestResource fetched));

			Assert.AreSame(
				resource,
				fetched);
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
		}

		[Test]
		public void Remove_FreesHandleAndLogs()
		{
			registry.TryAllocate(
				out int handle,
				out _);

			registry.Remove(handle);

			Assert.IsFalse(
				registry.Has(handle));

			Assert.AreEqual(
				0,
				repository.Count);

			CollectionAssert.AreEqual(
				new[] { handle },
				freeHandles);

			CollectionAssert.AreEqual(
				new[]
				{
					$"ALLOCATED RESOURCE, HANDLE: {handle}",
					$"REMOVED RESOURCE, HANDLE: {handle}",
				},
				logger.Messages);
		}

		[Test]
		public void TryRemove_PinsReturnValuesAndFreesHandle()
		{
			Assert.IsFalse(
				registry.TryRemove(default));

			Assert.IsFalse(
				registry.TryRemove(999));

			Assert.AreEqual(
				0,
				freeHandles.Count);

			registry.TryAllocate(
				out int handle,
				out _);

			Assert.IsTrue(
				registry.TryRemove(handle));

			Assert.IsFalse(
				registry.Has(handle));

			CollectionAssert.AreEqual(
				new[] { handle },
				freeHandles);
		}

		[Test]
		public void EnumerationSurfaces_ReflectRepository()
		{
			registry.TryAllocate(
				out int first,
				out TestResource firstResource);

			registry.TryAllocate(
				out int second,
				out TestResource secondResource);

			CollectionAssert.AreEquivalent(
				new[] { first, second },
				registry.AllHandles);

			CollectionAssert.AreEquivalent(
				new[] { firstResource, secondResource },
				registry.AllResources);
		}

		[Test]
		public void SentinelHandle_IsRejectedEvenWhenPresentInRepository()
		{
			repository.Add(
				7,
				new TestResource(999));

			ResourceHandleRegistry<TestResource, int> guardRegistry =
				new ResourceHandleRegistry<TestResource, int>(
					repository,
					freeHandles,
					lastAllocated => lastAllocated + 1,
					() => new TestResource(nextResourceId++),
					logger,
					7);

			Assert.IsFalse(
				guardRegistry.Has(7));

			Assert.IsFalse(
				guardRegistry.TryGet(
					7,
					out TestResource sentinelResource));

			Assert.IsNull(sentinelResource);

			Assert.Catch<Exception>(
				() => guardRegistry.Get(7));

			guardRegistry.Remove(7);

			Assert.IsFalse(
				guardRegistry.TryRemove(7));

			Assert.IsTrue(
				repository.Has(7));

			Assert.AreEqual(
				0,
				freeHandles.Count);
		}
	}
}