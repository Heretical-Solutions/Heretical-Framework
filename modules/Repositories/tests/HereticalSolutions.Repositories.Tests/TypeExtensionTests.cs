using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Repositories.Factories;
using HereticalSolutions.Repositories.TypeExtensions;

namespace HereticalSolutions.Repositories.Tests
{
	[TestFixture]
	public class TypeExtensionTests
	{
		private interface IFoo
		{
		}

		private interface IGenericBar<T>
		{
		}

		private class BaseFoo
		{
		}

		private class Foo : BaseFoo, IFoo
		{
		}

		private class Bar : IGenericBar<int>
		{
		}

		private class Unrelated
		{
		}

		private static IRepository<Type, object> CreateDictionaryRepository()
		{
			return new RepositoryFactory(null)
				.BuildDictionaryRepository<Type, object>();
		}

		[Test]
		public void ExactType_Hit()
		{
			var repository = CreateDictionaryRepository();

			repository.Add(typeof(Foo), "exact");

			Assert.IsTrue(
				repository.HasTypeOrDerivatives<Foo, object>());

			Assert.IsTrue(
				repository.TryGetByTypeOrDerivative<Foo, object>(
					out var value));

			Assert.AreEqual("exact", value);
		}

		[Test]
		public void Interface_Hit()
		{
			var repository = CreateDictionaryRepository();

			repository.Add(typeof(IFoo), "interface");

			Assert.IsTrue(
				repository.HasTypeOrDerivatives<Foo, object>());

			Assert.IsTrue(
				repository.TryGetByTypeOrDerivative<Foo, object>(
					out var value));

			Assert.AreEqual("interface", value);
		}

		[Test]
		public void BaseType_Hit()
		{
			var repository = CreateDictionaryRepository();

			repository.Add(typeof(BaseFoo), "base");

			Assert.IsTrue(
				repository.HasTypeOrDerivatives<Foo, object>());

			Assert.IsTrue(
				repository.TryGetByTypeOrDerivative<Foo, object>(
					out var value));

			Assert.AreEqual("base", value);
		}

		[Test]
		public void GenericTypeDefinition_Hit()
		{
			var repository = CreateDictionaryRepository();

			repository.Add(
				typeof(IGenericBar<>),
				"generic definition");

			// Bar implements IGenericBar<int> — the probe should find the
			// open generic interface definition.
			Assert.IsTrue(
				repository.HasTypeOrDerivatives<Bar, object>());

			Assert.IsTrue(
				repository.TryGetByTypeOrDerivative<Bar, object>(
					out var value));

			Assert.AreEqual("generic definition", value);
		}

		[Test]
		public void Miss_ReturnsFalseWithDefault()
		{
			var repository = CreateDictionaryRepository();

			repository.Add(typeof(Foo), "exact");

			Assert.IsFalse(
				repository.HasTypeOrDerivatives<Unrelated, object>());

			Assert.IsFalse(
				repository.TryGetByTypeOrDerivative<Unrelated, object>(
					out var value));

			Assert.IsNull(value);
		}

		[Test]
		public void ProbeOrder_ExactWinsOverInterfaceAndBase()
		{
			var repository = CreateDictionaryRepository();

			repository.Add(typeof(IFoo), "interface");
			repository.Add(typeof(BaseFoo), "base");
			repository.Add(typeof(Foo), "exact");

			Assert.IsTrue(
				repository.TryGetByTypeOrDerivative<Foo, object>(
					out var value));

			Assert.AreEqual("exact", value);
		}

		[Test]
		public void TypeBasedOverload_MatchesGenericOverload()
		{
			var repository = CreateDictionaryRepository();

			repository.Add(typeof(IFoo), "interface");

			Assert.IsTrue(
				repository.HasTypeOrDerivatives<object>(typeof(Foo)));

			Assert.IsTrue(
				repository.TryGetByTypeOrDerivative(
					typeof(Foo),
					out object value));

			Assert.AreEqual("interface", value);
		}

		// NOTE: no B+ tree backing variant here — System.Type does not
		// implement IComparable, so Type keys are unsuitable for the ordered
		// backing (root plan, Caveat 4). The portable-surface rule (D11) is
		// pinned by the dictionary cases above.
	}
}
