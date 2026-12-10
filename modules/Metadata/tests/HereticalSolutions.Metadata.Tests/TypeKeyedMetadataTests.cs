using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Metadata;

namespace HereticalSolutions.Metadata.Tests
{
	[TestFixture]
	public class TypeKeyedMetadataTests
	{
		private interface IFoo
		{
		}

		private class Foo : IFoo
		{
		}

		private class Bar
		{
		}

		private static IMetadata CreateMetadata()
		{
			return new TypeKeyedMetadata();
		}

		[Test]
		public void TryAdd_Then_Has_Get()
		{
			var metadata = CreateMetadata();

			var foo = new Foo();

			Assert.IsTrue(metadata.TryAdd<IFoo>(foo));

			Assert.IsTrue(metadata.Has<IFoo>());
			Assert.IsTrue(metadata.Has(typeof(IFoo)));

			Assert.AreSame(foo, metadata.Get<IFoo>());
			Assert.AreSame(foo, metadata.Get(typeof(IFoo)));
		}

		[Test]
		public void TryAdd_Duplicate_ReturnsFalse()
		{
			var metadata = CreateMetadata();

			Assert.IsTrue(metadata.TryAdd<IFoo>(new Foo()));
			Assert.IsFalse(metadata.TryAdd<IFoo>(new Foo()));
			Assert.IsFalse(metadata.TryAdd(typeof(IFoo), new Foo()));
		}

		[Test]
		public void Set_AddsOrOverwrites()
		{
			var metadata = CreateMetadata();

			var first = new Foo();
			var second = new Foo();

			metadata.Set<IFoo>(first);
			Assert.AreSame(first, metadata.Get<IFoo>());

			metadata.Set<IFoo>(second);
			Assert.AreSame(second, metadata.Get<IFoo>());

			metadata.Set(typeof(IFoo), first);
			Assert.AreSame(first, metadata.Get<IFoo>());
		}

		[Test]
		public void TryGet_Missing_ReturnsFalse()
		{
			var metadata = CreateMetadata();

			Assert.IsFalse(metadata.TryGet<IFoo>(out var value));
			Assert.IsNull(value);

			Assert.IsFalse(metadata.TryGet(typeof(IFoo), out var valueObject));
			Assert.IsNull(valueObject);
		}

		[Test]
		public void Get_Missing_Throws()
		{
			var metadata = CreateMetadata();

			Assert.Throws<KeyNotFoundException>(() => metadata.Get<IFoo>());
			Assert.Throws<KeyNotFoundException>(() => metadata.Get(typeof(IFoo)));
		}

		[Test]
		public void Remove_Behaves()
		{
			var metadata = CreateMetadata();

			metadata.Set<IFoo>(new Foo());

			Assert.IsTrue(metadata.Remove<IFoo>());
			Assert.IsFalse(metadata.Remove<IFoo>());
			Assert.IsFalse(metadata.Has<IFoo>());

			metadata.Set<IFoo>(new Foo());
			Assert.IsTrue(metadata.Remove(typeof(IFoo)));
		}

		[Test]
		public void Clear_EmptiesContainer()
		{
			var metadata = CreateMetadata();

			metadata.Set<IFoo>(new Foo());
			metadata.Set<Bar>(new Bar());

			metadata.Clear();

			Assert.IsFalse(metadata.Has<IFoo>());
			Assert.IsFalse(metadata.Has<Bar>());
			Assert.IsFalse(metadata.Keys.Any());
		}

		[Test]
		public void Keys_EnumerateRegisteredTypes()
		{
			var metadata = CreateMetadata();

			metadata.Set<IFoo>(new Foo());
			metadata.Set<Bar>(new Bar());

			var keys = metadata.Keys.ToList();

			Assert.AreEqual(2, keys.Count);
			Assert.Contains(typeof(IFoo), keys);
			Assert.Contains(typeof(Bar), keys);
		}

		[Test]
		public void ReadOnlyView_ForwardsReads()
		{
			var metadata = CreateMetadata();

			var foo = new Foo();
			metadata.Set<IFoo>(foo);

			IReadOnlyMetadata view = new ReadOnlyMetadataView(metadata);

			Assert.IsTrue(view.Has<IFoo>());
			Assert.AreSame(foo, view.Get<IFoo>());
			Assert.IsTrue(view.TryGet<IFoo>(out var value));
			Assert.AreSame(foo, value);
		}
	}
}
