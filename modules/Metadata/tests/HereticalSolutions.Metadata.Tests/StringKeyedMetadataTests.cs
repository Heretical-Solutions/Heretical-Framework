using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Metadata;

namespace HereticalSolutions.Metadata.Tests
{
	[TestFixture]
	public class StringKeyedMetadataTests
	{
		private static IKeyedMetadata<string> CreateMetadata()
		{
			return new StringKeyedMetadata();
		}

		[Test]
		public void TryAdd_Then_Has_Get()
		{
			var metadata = CreateMetadata();

			Assert.IsTrue(metadata.TryAdd("health", 100));

			Assert.IsTrue(metadata.Has("health"));
			Assert.AreEqual(100, metadata.Get("health"));
			Assert.AreEqual(100, metadata.Get<int>("health"));
		}

		[Test]
		public void TryAdd_Duplicate_ReturnsFalse()
		{
			var metadata = CreateMetadata();

			Assert.IsTrue(metadata.TryAdd("key", 1));
			Assert.IsFalse(metadata.TryAdd("key", 2));

			Assert.AreEqual(1, metadata.Get<int>("key"));
		}

		[Test]
		public void Set_AddsOrOverwrites()
		{
			var metadata = CreateMetadata();

			metadata.Set("key", 1);
			Assert.AreEqual(1, metadata.Get<int>("key"));

			metadata.Set("key", 2);
			Assert.AreEqual(2, metadata.Get<int>("key"));
		}

		[Test]
		public void TryGet_Missing_ReturnsFalse()
		{
			var metadata = CreateMetadata();

			Assert.IsFalse(metadata.TryGet("missing", out object value));
			Assert.IsNull(value);

			Assert.IsFalse(metadata.TryGet<int>("missing", out int typedValue));
			Assert.AreEqual(0, typedValue);
		}

		[Test]
		public void Get_WrongType_ThrowsInvalidCast()
		{
			var metadata = CreateMetadata();

			metadata.Set("key", "a string");

			Assert.Throws<InvalidCastException>(() => metadata.Get<int>("key"));
		}

		[Test]
		public void Remove_And_Clear()
		{
			var metadata = CreateMetadata();

			metadata.Set("a", 1);
			metadata.Set("b", 2);

			Assert.IsTrue(metadata.Remove("a"));
			Assert.IsFalse(metadata.Remove("a"));

			metadata.Clear();

			Assert.IsFalse(metadata.Has("b"));
			Assert.IsFalse(metadata.Keys.Any());
		}

		[Test]
		public void Keys_Enumerate()
		{
			var metadata = CreateMetadata();

			metadata.Set("a", 1);
			metadata.Set("b", 2);

			var keys = metadata.Keys.ToList();

			Assert.AreEqual(2, keys.Count);
			Assert.Contains("a", keys);
			Assert.Contains("b", keys);
		}
	}
}
