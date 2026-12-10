using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Collections.Factories;
using HereticalSolutions.ObjectPools.Factories;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.Tests
{
	/// <summary>
	/// Read-behaviour matrix for both backings (dictionary and B+ tree),
	/// exercising them through the <see cref="IRepository{TKey, TValue}"/>
	/// contract only.
	/// </summary>
	[TestFixture]
	public class ReadBehaviourTests
	{
		internal static IEnumerable<TestCaseData> RepositoryCases()
		{
			yield return new TestCaseData(
				(Func<IRepository<string, int>>)(() =>
					new RepositoryFactory(null)
						.BuildDictionaryRepository<string, int>()))
				.SetName("Dictionary: {m}");

			yield return new TestCaseData(
				(Func<IRepository<string, int>>)(() =>
					new BPlusTreeRepositoryFactory(
						new CollectionFactory(
							new PoolCoreFactory(),
							null),
						null)
						.BuildBPlusTreeRepository<string, int>()))
				.SetName("BPlusTree: {m}");
		}

		[TestCaseSource(nameof(RepositoryCases))]
		public void Has_OnEmpty_ReturnsFalse(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			Assert.IsFalse(repository.Has("a"));
		}

		[TestCaseSource(nameof(RepositoryCases))]
		public void Has_AfterAdd_ReturnsTrue(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			repository.Add("a", 1);

			Assert.IsTrue(repository.Has("a"));
			Assert.IsFalse(repository.Has("b"));
		}

		[TestCaseSource(nameof(RepositoryCases))]
		public void Get_ReturnsValue(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			repository.Add("a", 42);

			Assert.AreEqual(42, repository.Get("a"));
		}

		[TestCaseSource(nameof(RepositoryCases))]
		public void Get_OnMissingKey_ThrowsKeyNotFound(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			Assert.Throws<KeyNotFoundException>(
				() => repository.Get("missing"));
		}

		[TestCaseSource(nameof(RepositoryCases))]
		public void TryGet_OnMissingKey_ReturnsFalseWithDefault(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			Assert.IsFalse(repository.TryGet("missing", out var value));
			Assert.AreEqual(0, value);
		}

		[TestCaseSource(nameof(RepositoryCases))]
		public void TryGet_OnPresentKey_ReturnsTrueWithValue(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			repository.Add("a", 42);

			Assert.IsTrue(repository.TryGet("a", out var value));
			Assert.AreEqual(42, value);
		}

		[TestCaseSource(nameof(RepositoryCases))]
		public void IndexerGet_MirrorsGet(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			repository.Add("a", 42);

			Assert.AreEqual(42, repository["a"]);

			Assert.Throws<KeyNotFoundException>(
				() =>
				{
					var _ = repository["missing"];
				});
		}

		[TestCaseSource(nameof(RepositoryCases))]
		public void Count_ReflectsPairsAcrossMixedOperations(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			Assert.AreEqual(0, repository.Count);

			repository.Add("a", 1);
			repository.Add("b", 2);

			Assert.AreEqual(2, repository.Count);

			repository.Remove("a");

			Assert.AreEqual(1, repository.Count);

			repository.Clear();

			Assert.AreEqual(0, repository.Count);
		}
	}
}
