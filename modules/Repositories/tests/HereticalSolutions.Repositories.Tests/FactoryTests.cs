using System;

using NUnit.Framework;

using HereticalSolutions.Collections.Factories;
using HereticalSolutions.ObjectPools.Factories;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.Tests
{
	[TestFixture]
	public class FactoryTests
	{
		private class PlainKey
		{
			// No IComparable — unsuitable for the B+ tree backing.
		}

		[Test]
		public void RepositoryFactory_ReturnsWorkingInterfaceTypedRepository()
		{
			IRepository<string, int> repository =
				new RepositoryFactory(null)
					.BuildDictionaryRepository<string, int>();

			Assert.IsNotNull(repository);

			repository.Add("a", 1);

			Assert.AreEqual(1, repository.Get("a"));
		}

		[Test]
		public void RepositoryFactory_ComparerOverload_ComparerRespected()
		{
			var repository = new RepositoryFactory(null)
				.BuildDictionaryRepository<string, int>(
					StringComparer.OrdinalIgnoreCase);

			repository.Add("Alpha", 1);

			Assert.IsTrue(repository.Has("ALPHA"));
			Assert.AreEqual(1, repository.Get("alpha"));

			Assert.IsFalse(repository.TryAdd("ALPHA", 2));
		}

		[Test]
		public void RepositoryFactory_InstanceRepository_Works()
		{
			IInstanceRepository repository =
				new RepositoryFactory(null)
					.BuildDictionaryInstanceRepository();

			Assert.IsNotNull(repository);

			repository.Add<string>("hello");

			Assert.AreEqual("hello", repository.Get<string>());
		}

		[Test]
		public void BPlusTreeRepositoryFactory_DefaultAndProvidedTree_Work()
		{
			var factory = new BPlusTreeRepositoryFactory(
				new CollectionFactory(
					new PoolCoreFactory(),
					null),
				null);

			IRepository<string, int> defaultTree =
				factory.BuildBPlusTreeRepository<string, int>();

			defaultTree.Add("a", 1);

			Assert.AreEqual(1, defaultTree.Get("a"));

			var providedTree = new CollectionFactory(
				new PoolCoreFactory(),
				null)
				.BuildBPlusTreeMap<string, int>();

			IRepository<string, int> provided =
				factory.BuildBPlusTreeRepository<string, int>(
					providedTree);

			provided.Add("b", 2);

			Assert.AreEqual(2, provided.Get("b"));
			Assert.IsTrue(providedTree.Search("b", out _));
		}

		[Test]
		public void TwoFactoryBuiltRepositories_AreIndependent()
		{
			var factory = new RepositoryFactory(null);

			var first = factory.BuildDictionaryRepository<string, int>();
			var second = factory.BuildDictionaryRepository<string, int>();

			first.Add("a", 1);

			Assert.AreEqual(1, first.Count);
			Assert.AreEqual(0, second.Count);
		}

		[Test]
		public void BPlusTree_UnsuitableKeyType_FailsAtFirstOrderedOperation()
		{
			var repository = new BPlusTreeRepositoryFactory(
				new CollectionFactory(
					new PoolCoreFactory(),
					null),
				null)
				.BuildBPlusTreeRepository<PlainKey, int>();

			repository.Add(new PlainKey(), 1);

			// Comparer<PlainKey>.Default cannot compare — the failure
			// surfaces at the first operation that compares keys (Caveat 4).
			Assert.Throws<ArgumentException>(
				() => repository.Add(new PlainKey(), 2));
		}
	}
}
