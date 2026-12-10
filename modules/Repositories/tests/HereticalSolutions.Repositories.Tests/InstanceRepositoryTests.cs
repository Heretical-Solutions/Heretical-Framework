using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.Tests
{
	[TestFixture]
	public class InstanceRepositoryTests
	{
		private class Foo
		{
		}

		private interface IBar
		{
		}

		private class Bar : IBar
		{
		}

		private static IInstanceRepository CreateRepository()
		{
			return new RepositoryFactory(null)
				.BuildDictionaryInstanceRepository();
		}

		[Test]
		public void GenericAndTypePaths_KeyIdentically()
		{
			var repository = CreateRepository();

			var foo = new Foo();

			repository.Add<Foo>(foo);

			Assert.IsTrue(repository.Has(typeof(Foo)));
			Assert.AreSame(foo, repository.Get(typeof(Foo)));

			var repository2 = CreateRepository();

			repository2.Add(typeof(Foo), foo);

			Assert.IsTrue(repository2.Has<Foo>());
			Assert.AreSame(foo, repository2.Get<Foo>());
		}

		[Test]
		public void Read_MissingType_ThrowsOrReturnsFalse()
		{
			var repository = CreateRepository();

			Assert.IsFalse(repository.Has<Foo>());

			Assert.Throws<KeyNotFoundException>(
				() => repository.Get<Foo>());

			Assert.Throws<KeyNotFoundException>(
				() => repository.Get(typeof(Foo)));

			Assert.IsFalse(repository.TryGet<Foo>(out var generic));
			Assert.IsNull(generic);

			Assert.IsFalse(repository.TryGet(typeof(Foo), out var typed));
			Assert.IsNull(typed);
		}

		[Test]
		public void Add_OnExistingType_ThrowsOnBothPaths()
		{
			var repository = CreateRepository();

			repository.Add<Foo>(new Foo());

			// Normalized (D4): the Type-based path must throw too (V1's
			// Add(Type, object) silently upserted).
			Assert.Throws<ArgumentException>(
				() => repository.Add<Foo>(new Foo()));

			Assert.Throws<ArgumentException>(
				() => repository.Add(typeof(Foo), new Foo()));

			Assert.AreEqual(1, repository.Count);
		}

		[Test]
		public void TryAdd_OnExistingType_ReturnsFalse()
		{
			var repository = CreateRepository();

			var foo = new Foo();

			Assert.IsTrue(repository.TryAdd<Foo>(foo));

			Assert.IsFalse(repository.TryAdd<Foo>(new Foo()));
			Assert.IsFalse(repository.TryAdd(typeof(Foo), new Foo()));

			Assert.AreSame(foo, repository.Get<Foo>());
		}

		[Test]
		public void Update_And_AddOrUpdate_BehavePerContract()
		{
			var repository = CreateRepository();

			Assert.Throws<KeyNotFoundException>(
				() => repository.Update<Foo>(new Foo()));

			Assert.IsFalse(repository.TryUpdate(typeof(Foo), new Foo()));

			repository.AddOrUpdate<Foo>(new Foo());

			Assert.AreEqual(1, repository.Count);

			var replacement = new Foo();

			repository.Update<Foo>(replacement);

			Assert.AreSame(replacement, repository.Get<Foo>());

			var upserted = new Foo();

			repository.AddOrUpdate(typeof(Foo), upserted);

			Assert.AreSame(upserted, repository.Get<Foo>());
		}

		[Test]
		public void Indexer_GetSet_PerContract()
		{
			var repository = CreateRepository();

			var foo = new Foo();

			repository[typeof(Foo)] = foo;

			Assert.AreSame(foo, repository[typeof(Foo)]);

			Assert.Throws<KeyNotFoundException>(
				() =>
				{
					var _ = repository[typeof(Bar)];
				});
		}

		[Test]
		public void Remove_BehavesPerContract()
		{
			var repository = CreateRepository();

			repository.Add<Foo>(new Foo());

			Assert.Throws<KeyNotFoundException>(
				() => repository.Remove<Bar>());

			Assert.IsFalse(repository.TryRemove(typeof(Bar)));

			Assert.IsTrue(repository.TryRemove<Foo>());

			repository.Add(typeof(Foo), new Foo());

			repository.Remove(typeof(Foo));

			Assert.AreEqual(0, repository.Count);
		}

		[Test]
		public void Count_Keys_Values_ReflectContents()
		{
			var repository = CreateRepository();

			var foo = new Foo();

			repository.Add<Foo>(foo);
			repository.Add<int>(42);

			Assert.AreEqual(2, repository.Count);

			CollectionAssert.AreEquivalent(
				new[] { typeof(Foo), typeof(int) },
				repository.Keys.ToArray());

			CollectionAssert.AreEquivalent(
				new object[] { foo, 42 },
				repository.Values.ToArray());
		}

		[Test]
		public void HeterogeneousValues_BoxedValueTypesRoundTrip()
		{
			var repository = CreateRepository();

			repository.Add<int>(42);
			repository.Add<string>("hello");

			Assert.AreEqual(42, repository.Get<int>());
			Assert.AreEqual("hello", repository.Get<string>());

			Assert.IsTrue(repository.TryGet<int>(out var intValue));
			Assert.AreEqual(42, intValue);
		}

		[Test]
		public void InterfaceRegistration_IsExactKeyOnly()
		{
			var repository = CreateRepository();

			var bar = new Bar();

			// Registered under the interface type explicitly (Caveat 9)...
			repository.Add(typeof(IBar), bar);

			Assert.IsTrue(repository.Has(typeof(IBar)));

			// ...and is NOT hit by the implementing class key.
			Assert.IsFalse(repository.Has<Bar>());
		}
	}
}
