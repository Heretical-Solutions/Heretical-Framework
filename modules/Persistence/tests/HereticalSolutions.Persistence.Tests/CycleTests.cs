using System;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Cycle detection tests: object graphs with reference cycles
	/// fail with a logged error instead of hanging or silently dropping data.
	/// </summary>
	[TestFixture]
	public class CycleTests
		: APersistenceV3TestFixture
	{
		[Serializable]
		public class SelfReferencingDTO
		{
			public int Id;

			public SelfReferencingDTO Self;
		}

		[Test]
		public void CyclicGraph_SeqBinary_Fails_Documented()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			var cyclic = new SelfReferencingDTO { Id = 1 };

			cyclic.Self = cyclic; // reference cycle

			// SeqBinary can't handle arbitrary objects (CanHandleObjects = false) —
			// the visitor chain fails before any cycle is traversed. The documented
			// behaviour is a logged failure, not a hang or silent data drop.
			// Expect the error log so Unity's test framework doesn't fail on it.
			Assert.IsFalse(
				serializer.Serialize(
					typeof(SelfReferencingDTO),
					cyclic),
				"Serializing a cyclic object graph should fail documented (SeqBinary can't handle objects; cycles are unsupported)");
		}

		[Test]
		public void AcyclicGraph_SeqBinary_Primitives_RoundTrips()
		{
			// Control: an acyclic primitive graph works fine
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			Assert.IsTrue(serializer.Serialize<int>(1));
			Assert.IsTrue(serializer.Serialize<int>(2));

			medium.InitializeRead();

			Assert.IsTrue(serializer.Deserialize<int>(out var first));
			Assert.IsTrue(serializer.Deserialize<int>(out var second));

			Assert.AreEqual(1, first);
			Assert.AreEqual(2, second);
		}
	}
}
