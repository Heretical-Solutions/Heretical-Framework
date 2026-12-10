using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Collections.Factories;
using HereticalSolutions.ObjectPools.Factories;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.Tests
{
	[TestFixture]
	public class EnumerationTests
	{
		[Test]
		public void KeysAndValues_YieldStoredContents_Dictionary()
		{
			var repository = new RepositoryFactory(null)
				.BuildDictionaryRepository<string, int>();

			repository.Add("a", 1);
			repository.Add("b", 2);

			CollectionAssert.AreEquivalent(
				new[] { "a", "b" },
				repository.Keys.ToArray());

			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				repository.Values.ToArray());
		}

		[Test]
		public void KeysAndValues_YieldStoredContents_BPlusTree()
		{
			var repository = new BPlusTreeRepositoryFactory(
				new CollectionFactory(
					new PoolCoreFactory(),
					null),
				null)
				.BuildBPlusTreeRepository<string, int>();

			repository.Add("a", 1);
			repository.Add("b", 2);

			CollectionAssert.AreEquivalent(
				new[] { "a", "b" },
				repository.Keys.ToArray());

			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				repository.Values.ToArray());
		}

		[Test]
		public void BPlusTree_KeysEnumerateInAscendingKeyOrder()
		{
			var repository = new BPlusTreeRepositoryFactory(
				new CollectionFactory(
					new PoolCoreFactory(),
					null),
				null)
				.BuildBPlusTreeRepository<int, string>();

			var inserted = new[] { 42, 7, 99, 1, 500, 23, 64, 3 };

			foreach (var key in inserted)
			{
				repository.Add(key, $"value{key}");
			}

			CollectionAssert.AreEqual(
				inserted.OrderBy(key => key).ToArray(),
				repository.Keys.ToArray(),
				"B+ tree keys must enumerate in ascending order");

			// Values follow the key order.
			CollectionAssert.AreEqual(
				inserted
					.OrderBy(key => key)
					.Select(key => $"value{key}")
					.ToArray(),
				repository.Values.ToArray());
		}

		[Test]
		public void Enumeration_IsLive_ReflectsStateAtEnumerationTime()
		{
			var repository = new RepositoryFactory(null)
				.BuildDictionaryRepository<string, int>();

			repository.Add("a", 1);
			repository.Add("b", 2);

			repository.Remove("a");

			CollectionAssert.AreEquivalent(
				new[] { "b" },
				repository.Keys.ToArray());
		}
	}
}
