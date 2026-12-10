using System;
using System.Collections.Generic;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Whole-vs-sequential arbitration tests: the same visitor +
	/// class serializes whole-DTO on document formats and member-by-member on
	/// sequential formats, with the format's IsSequential flag driving the path.
	/// </summary>
	[TestFixture]
	public class ArbitrationTests
		: APersistenceV3TestFixture
	{
		[Test]
		public void Dictionary_WholeVsSequential_BothPaths_Correct()
		{
			var dictionary = new Dictionary<string, int>
			{
				["a"] = 1,
				["b"] = 2
			};

			// Sequential path (SeqBinary + memory stream)
			var seqSerializer = BuildSerializer();

			var seqMedium = persistenceFactory.BuildMemoryStreamMedium();

			seqSerializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => seqMedium)
				.Build(seqSerializer);

			Assert.IsTrue(seqSerializer.Serialize(
				typeof(Dictionary<string, int>),
				dictionary));

			seqMedium.InitializeRead();

			Assert.IsTrue(seqSerializer.Deserialize(
				typeof(Dictionary<string, int>),
				out var seqReadBackObject));

			var seqReadBack = (Dictionary<string, int>)seqReadBackObject;

			Assert.AreEqual(2, seqReadBack.Count);
			Assert.AreEqual(1, seqReadBack["a"]);
			Assert.AreEqual(2, seqReadBack["b"]);

#if JSON_SUPPORT
			// Whole-DTO path (JSON + cached string)
			var jsonFactory = new HereticalSolutions.Persistence.JSON.Factories.JSONPersistenceFactory(
				loggerResolver: null);

			var jsonSerializer = BuildSerializer();

			var jsonMedium = persistenceFactory.BuildCachedStringMedium();

			jsonSerializer
				.New()
				.ToFormat(() => jsonFactory.BuildJSONSerializer())
				.AsMedium(() => jsonMedium)
				.Build(jsonSerializer);

			Assert.IsTrue(jsonSerializer.Serialize(
				typeof(Dictionary<string, int>),
				dictionary));

			Assert.IsTrue(jsonSerializer.Deserialize(
				typeof(Dictionary<string, int>),
				out var jsonReadBackObject));

			var jsonReadBack = (Dictionary<string, int>)jsonReadBackObject;

			Assert.AreEqual(2, jsonReadBack.Count);
			Assert.AreEqual(1, jsonReadBack["a"]);
			Assert.AreEqual(2, jsonReadBack["b"]);

			// Both paths produce equivalent results
			Assert.AreEqual(seqReadBack, jsonReadBack);
#endif
		}

		[Test]
		public void SequentialFormat_RejectsWholeObjectFormat_ForBlock()
		{
			// Stage 12.5 A4 / Stage 4.5: block + whole-object format is rejected
			// by the visitor with a documented error (whole-object formats can't
			// bound their output into a window)
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildCachedStringMedium();

			serializer
				.New()
				.ToRawObject()
				.AsMedium(() => medium)
				.Build(serializer);

			var blockSerializer = (HereticalSolutions.Persistence.IBlockSerializer)serializer;

			// RawObject is not sequential — block dictionary serialization must fail.
			// The visitor logs an error; expect it so Unity's test framework doesn't
			// fail the test on the unhandled log.
			Assert.IsFalse(
				blockSerializer.SerializeBlock(
					typeof(Dictionary<string, int>),
					new Dictionary<string, int> { ["a"] = 1 },
					blockOffset: 0,
					blockSize: -1,
					bufferRules: 0),
				"Block serialization with a non-sequential format should fail documented");
		}
	}
}
