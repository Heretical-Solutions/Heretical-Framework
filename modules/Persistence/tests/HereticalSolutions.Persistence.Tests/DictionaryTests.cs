using System;
using System.Collections.Generic;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Dictionary round-trip tests — the design-validation case.
	/// Covers typed dictionaries and heterogeneous `Dictionary&lt;string, object&gt;`
	///  through the sequential path (Path C).
	/// </summary>
	[TestFixture]
	public class DictionaryTests
		: APersistenceV3TestFixture
	{
		[Test]
		public void TypedDictionary_SeqBinary_RoundTrips()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			var dictionary = new Dictionary<string, int>
			{
				["health"] = 100,
				["mana"] = 50,
				["level"] = 7
			};

			Assert.IsTrue(serializer.Serialize(
				typeof(Dictionary<string, int>),
				dictionary));

			medium.InitializeRead();

			Assert.IsTrue(serializer.Deserialize(
				typeof(Dictionary<string, int>),
				out var readBackObject));

			var readBack = (Dictionary<string, int>)readBackObject;

			Assert.AreEqual(3, readBack.Count);
			Assert.AreEqual(100, readBack["health"]);
			Assert.AreEqual(50, readBack["mana"]);
			Assert.AreEqual(7, readBack["level"]);
		}

		[Test]
		public void HeterogeneousDictionary_SeqBinary_RoundTrips()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			// D5: Dictionary<string, object> with heterogeneous runtime-typed values
			var dictionary = new Dictionary<string, object>
			{
				["hp"] = 100,
				["name"] = "hero",
				["position"] = new float[] { 1.0f, 2.0f, 3.0f },
				["nothing"] = null
			};

			Assert.IsTrue(serializer.Serialize(
				typeof(Dictionary<string, object>),
				dictionary));

			medium.InitializeRead();

			Assert.IsTrue(serializer.Deserialize(
				typeof(Dictionary<string, object>),
				out var readBackObject));

			var readBack = (Dictionary<string, object>)readBackObject;

			Assert.AreEqual(4, readBack.Count);
			Assert.AreEqual(100, readBack["hp"]);
			Assert.AreEqual("hero", readBack["name"]);
			Assert.IsNull(readBack["nothing"]);

			var position = (float[])readBack["position"];
			Assert.AreEqual(3, position.Length);
			Assert.AreEqual(1.0f, position[0]);
			Assert.AreEqual(3.0f, position[2]);
		}

		[Test]
		public void Dictionary_Populate_ClearsAndReAdds_InPlace()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			var source = new Dictionary<string, int>
			{
				["a"] = 1,
				["b"] = 2
			};

			Assert.IsTrue(serializer.Serialize(
				typeof(Dictionary<string, int>),
				source));

			// The target already has content — populate must Clear + re-add (D3)
			var target = new Dictionary<string, int>
			{
				["stale"] = 999
			};

			var targetReference = target;

			medium.InitializeRead();

			Assert.IsTrue(serializer.Populate(
				typeof(Dictionary<string, int>),
				target));

			// Reference identity preserved
			Assert.AreSame(targetReference, target);

			// Contents replaced, not merged
			Assert.AreEqual(2, target.Count);
			Assert.IsFalse(target.ContainsKey("stale"));
			Assert.AreEqual(1, target["a"]);
			Assert.AreEqual(2, target["b"]);
		}
	}
}
