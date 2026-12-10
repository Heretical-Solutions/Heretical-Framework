using System;
using System.Collections.Generic;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Block variant tests: block operations on sequential formats within a
	/// medium window.
	/// </summary>
	[TestFixture]
	public class BlockVariantTests
		: APersistenceV3TestFixture
	{
		[Test]
		public void Primitive_SeqBinary_Block_RoundTrips()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			var blockSerializer = (IBlockSerializer)serializer;

			Assert.IsTrue(blockSerializer.SerializeBlock<int>(
				42,
				blockOffset: 0,
				blockSize: -1,
				bufferRules: EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS));

			medium.InitializeRead();

			Assert.IsTrue(blockSerializer.DeserializeBlock<int>(
				out var readBack,
				blockOffset: 0,
				blockSize: -1,
				bufferRules: EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS));

			Assert.AreEqual(42, readBack);
		}

		[Test]
		public void TypedDictionary_SeqBinary_Block_RoundTrips()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			var blockSerializer = (IBlockSerializer)serializer;

			var dictionary = new Dictionary<string, int>
			{
				["a"] = 1,
				["b"] = 2
			};

			Assert.IsTrue(blockSerializer.SerializeBlock(
				typeof(Dictionary<string, int>),
				dictionary,
				blockOffset: 0,
				blockSize: -1,
				bufferRules: EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS));

			medium.InitializeRead();

			Assert.IsTrue(blockSerializer.DeserializeBlock(
				typeof(Dictionary<string, int>),
				out var readBackObject,
				blockOffset: 0,
				blockSize: -1,
				bufferRules: EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS));

			var readBack = (Dictionary<string, int>)readBackObject;

			Assert.AreEqual(2, readBack.Count);
			Assert.AreEqual(1, readBack["a"]);
			Assert.AreEqual(2, readBack["b"]);
		}
	}
}
