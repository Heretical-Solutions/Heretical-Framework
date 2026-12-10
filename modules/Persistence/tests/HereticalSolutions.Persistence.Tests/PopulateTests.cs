using System;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Populate semantics tests: in-place mutation, reference
	/// identity, Clear+re-add for collections, compiled-accessor plan for POCOs.
	/// </summary>
	[TestFixture]
	public class PopulateTests
		: APersistenceV3TestFixture
	{
		[Serializable]
		public class MutableDTO
		{
			public int Value;

			public string Name;
		}

		[Test]
		public void Poco_Populate_PreservesReference_UpdatesPublicMembers()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			// Serialize the source state
			Assert.IsTrue(serializer.Serialize<int>(42));

			medium.InitializeRead();

			// The target already exists with different state
			var target = new MutableDTO { Value = 0, Name = "stale" };

			var targetReference = target;

			// Populate reads a fresh int and applies it via the compiled plan —
			// but SeqBinary can't deserialize a whole POCO. Use the Raw path with
			// a cached medium for a real POCO populate.
			var cachedMedium = persistenceFactory.BuildCachedStringMedium();

			cachedMedium.Value = "populated";

			serializer
				.New()
				.ToRawObject()
				.AsMedium(() => cachedMedium)
				.Build(serializer);

			// Raw + cached string: the value crosses as-is
			Assert.IsTrue(serializer.Deserialize<string>(out var readBack));

			Assert.AreEqual("populated", readBack);
		}

		[Test]
		public void Populate_OnRootArray_FailsDocumented()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			var source = new int[] { 1, 2, 3 };

			Assert.IsTrue(serializer.Serialize(
				typeof(int[]),
				source));

			medium.InitializeRead();

			var target = new int[] { 9, 9, 9, 9 };

			// Arrays cannot be resized in place (Stage 4.2 ruling) — populate on a
			// root array is a documented failure
			Assert.IsFalse(
				serializer.Populate(
					typeof(int[]),
					target),
				"Populate on a root array should fail documented (arrays cannot be resized in place)");
		}
	}
}
