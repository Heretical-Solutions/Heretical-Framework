using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace HereticalSolutions.Repositories.Tests
{
	/// <summary>
	/// Write-behaviour matrix for both backings — pins the normalized
	/// semantics (D4: Add throws on duplicate on ALL backings) and the
	/// exception contracts (D12).
	/// </summary>
	[TestFixture]
	public class WriteBehaviourTests
	{
		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void Add_MakesValueRetrievable(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			repository.Add("a", 1);

			Assert.AreEqual(1, repository.Get("a"));
			Assert.AreEqual(1, repository.Count);
		}

		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void Add_OnExistingKey_Throws_StateUnchanged(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			repository.Add("a", 1);

			// D4: normalized across ALL backings (V1's B+ tree silently
			// upserted).
			Assert.Throws<ArgumentException>(
				() => repository.Add("a", 2));

			Assert.AreEqual(1, repository.Get("a"));
			Assert.AreEqual(1, repository.Count);
		}

		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void TryAdd_HappyPathTrue_DuplicateFalse_StateUnchanged(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			Assert.IsTrue(repository.TryAdd("a", 1));

			Assert.IsFalse(repository.TryAdd("a", 2));

			Assert.AreEqual(1, repository.Get("a"));
			Assert.AreEqual(1, repository.Count);
		}

		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void Update_RewritesValue_MissingKeyThrows(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			repository.Add("a", 1);

			repository.Update("a", 2);

			Assert.AreEqual(2, repository.Get("a"));

			Assert.Throws<KeyNotFoundException>(
				() => repository.Update("missing", 3));
		}

		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void TryUpdate_MissingFalse_PresentTrue(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			Assert.IsFalse(repository.TryUpdate("missing", 1));

			repository.Add("a", 1);

			Assert.IsTrue(repository.TryUpdate("a", 2));

			Assert.AreEqual(2, repository.Get("a"));
		}

		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void AddOrUpdate_AddsWhenMissing_UpdatesWhenPresent(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			repository.AddOrUpdate("a", 1);

			Assert.AreEqual(1, repository.Get("a"));

			repository.AddOrUpdate("a", 2);

			Assert.AreEqual(2, repository.Get("a"));
			Assert.AreEqual(1, repository.Count);
		}

		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void IndexerSet_IsUpsert(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			repository["a"] = 1;

			Assert.AreEqual(1, repository.Get("a"));

			repository["a"] = 2;

			Assert.AreEqual(2, repository.Get("a"));
			Assert.AreEqual(1, repository.Count);
		}

		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void Remove_RemovesPair_MissingKeyThrows(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			repository.Add("a", 1);

			repository.Remove("a");

			Assert.IsFalse(repository.Has("a"));

			Assert.Throws<KeyNotFoundException>(
				() => repository.Remove("a"));
		}

		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void TryRemove_MissingFalse_PresentTrue(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			Assert.IsFalse(repository.TryRemove("missing"));

			repository.Add("a", 1);

			Assert.IsTrue(repository.TryRemove("a"));

			Assert.IsFalse(repository.Has("a"));
		}

		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void Clear_EmptiesRepository(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			repository.Add("a", 1);
			repository.Add("b", 2);

			repository.Clear();

			Assert.AreEqual(0, repository.Count);
			Assert.IsFalse(repository.Has("a"));
		}

		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void Churn_KeepsCountAndContentsConsistent(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			var expected = new Dictionary<string, int>();

			// Enough elements to force B+ tree node splits and merges.
			for (int i = 0; i < 500; i++)
			{
				string key = $"key{i}";

				repository.Add(key, i);

				expected.Add(key, i);
			}

			for (int i = 0; i < 500; i += 2)
			{
				string key = $"key{i}";

				Assert.IsTrue(repository.TryRemove(key));

				expected.Remove(key);
			}

			for (int i = 1; i < 500; i += 2)
			{
				string key = $"key{i}";

				repository.Update(key, i * 10);

				expected[key] = i * 10;
			}

			Assert.AreEqual(expected.Count, repository.Count);

			foreach (var pair in expected)
			{
				Assert.AreEqual(
					pair.Value,
					repository.Get(pair.Key),
					$"Value mismatch at {pair.Key}");
			}
		}

		[TestCaseSource(
			typeof(ReadBehaviourTests),
			nameof(ReadBehaviourTests.RepositoryCases))]
		public void AddOrUpdate_UpsertNeverDuplicatesKeys(
			Func<IRepository<string, int>> repositoryFactory)
		{
			var repository = repositoryFactory();

			// Repeated upserts of the same key must leave exactly one pair
			// (pins the tree backing's remove-then-insert guard).
			for (int i = 0; i < 10; i++)
			{
				repository.AddOrUpdate("a", i);
			}

			Assert.AreEqual(1, repository.Count);
			Assert.AreEqual(9, repository.Get("a"));
			Assert.AreEqual(
				1,
				repository.Keys.Count());
		}
	}
}
