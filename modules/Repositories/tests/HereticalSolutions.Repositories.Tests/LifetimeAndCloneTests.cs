using System;

using NUnit.Framework;

using HereticalSolutions.Collections.Factories;
using HereticalSolutions.ObjectPools.Factories;

using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Stateful;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.Tests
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

		[Test]
		public void Clone_Dictionary_ProducesIndependentCopy()
		{
			var repository = new RepositoryFactory(null)
				.BuildDictionaryRepository<string, int>();

			repository.Add("a", 1);

			var clone = ((IGenericClonable<IRepository<string, int>>)repository)
				.Clone();

			Assert.AreEqual(1, clone.Count);
			Assert.AreEqual(1, clone.Get("a"));

			clone.Add("b", 2);

			Assert.AreEqual(1, repository.Count);
			Assert.IsFalse(repository.Has("b"));

			repository.Update("a", 42);

			Assert.AreEqual(1, clone.Get("a"));
		}

		[Test]
		public void Clone_BPlusTree_ProducesIndependentCopy()
		{
			var repository = new BPlusTreeRepositoryFactory(
				new CollectionFactory(
					new PoolCoreFactory(),
					null),
				null)
				.BuildBPlusTreeRepository<string, int>();

			repository.Add("a", 1);

			var clone = ((IGenericClonable<IRepository<string, int>>)repository)
				.Clone();

			Assert.AreEqual(1, clone.Count);
			Assert.AreEqual(1, clone.Get("a"));

			clone.Add("b", 2);

			Assert.AreEqual(1, repository.Count);
			Assert.IsFalse(repository.Has("b"));

			repository.Update("a", 42);

			Assert.AreEqual(1, clone.Get("a"));
		}

		[Test]
		public void Clone_InstanceRepository_ProducesIndependentCopy()
		{
			var repository = new RepositoryFactory(null)
				.BuildDictionaryInstanceRepository();

			repository.Add<string>("hello");

			var clone = ((IGenericClonable<IInstanceRepository>)repository)
				.Clone();

			Assert.AreEqual(1, clone.Count);
			Assert.AreEqual("hello", clone.Get<string>());

			clone.Add<int>(42);

			Assert.AreEqual(1, repository.Count);
			Assert.IsFalse(repository.Has<int>());
		}

		[Test]
		public void Cleanup_CascadesIntoValues_KeysUntouched_Dictionary()
		{
			var repository = new RepositoryFactory(null)
				.BuildDictionaryRepository<string, CleanuppableStub>();

			var stub = new CleanuppableStub();

			repository.Add("key", stub);
			repository.Add("other", new CleanuppableStub());

			repository.Cleanup();

			Assert.IsTrue(stub.CleanedUp);
			Assert.AreEqual(0, repository.Count);
		}

		[Test]
		public void Cleanup_CascadesIntoValues_BPlusTree()
		{
			var repository = new BPlusTreeRepositoryFactory(
				new CollectionFactory(
					new PoolCoreFactory(),
					null),
				null)
				.BuildBPlusTreeRepository<string, CleanuppableStub>();

			var stub = new CleanuppableStub();

			repository.Add("key", stub);

			repository.Cleanup();

			Assert.IsTrue(stub.CleanedUp);
			Assert.AreEqual(0, repository.Count);
		}

		[Test]
		public void Dispose_CascadesIntoValues_Dictionary()
		{
			var repository = new RepositoryFactory(null)
				.BuildDictionaryRepository<string, DisposableStub>();

			var stub = new DisposableStub();

			repository.Add("key", stub);

			repository.Dispose();

			Assert.IsTrue(stub.Disposed);
			Assert.AreEqual(0, repository.Count);
		}

		[Test]
		public void Dispose_CascadesIntoValues_BPlusTree()
		{
			var repository = new BPlusTreeRepositoryFactory(
				new CollectionFactory(
					new PoolCoreFactory(),
					null),
				null)
				.BuildBPlusTreeRepository<string, DisposableStub>();

			var stub = new DisposableStub();

			repository.Add("key", stub);

			repository.Dispose();

			Assert.IsTrue(stub.Disposed);
			Assert.AreEqual(0, repository.Count);
		}

		[Test]
		public void Cleanup_InstanceRepository_CascadesAndClears()
		{
			var repository = new RepositoryFactory(null)
				.BuildDictionaryInstanceRepository();

			var stub = new CleanuppableStub();

			repository.Add<CleanuppableStub>(stub);

			repository.Cleanup();

			Assert.IsTrue(stub.CleanedUp);
			Assert.AreEqual(0, repository.Count);
		}

		[Test]
		public void Cleanup_PlainValues_AreSimplyDropped()
		{
			var repository = new RepositoryFactory(null)
				.BuildDictionaryRepository<string, int>();

			repository.Add("a", 1);

			Assert.DoesNotThrow(() => repository.Cleanup());

			Assert.AreEqual(0, repository.Count);
		}
	}
}
