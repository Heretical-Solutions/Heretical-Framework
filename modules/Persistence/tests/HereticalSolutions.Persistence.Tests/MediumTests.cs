using System;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Medium tests: per-medium round-trips, append, buffer length (the
	/// GetBuffer regression), block windows.
	/// </summary>
	[TestFixture]
	public class MediumTests
		: APersistenceV3TestFixture
	{
		[Test]
		public void MemoryStream_Buffer_LengthEqualsWrittenLength()
		{
			// v1 regression: Buffer returned GetBuffer() capacity (trailing garbage)
			var medium = persistenceFactory.BuildMemoryStreamMedium();

			medium.InitializeWrite();

			medium.Write<byte[]>(new byte[] { 1, 2, 3, 4, 5 });

			var buffer = medium.Buffer;

			Assert.IsNotNull(buffer);

			Assert.AreEqual(
				5,
				buffer.Length,
				"MemoryStreamMedium.Buffer returned capacity, not written length (v1 GetBuffer bug)");

			medium.FinalizeWrite();
		}

		[Test]
		public void MemoryStream_Append_Appends()
		{
			var medium = persistenceFactory.BuildMemoryStreamMedium();

			medium.InitializeWrite();

			medium.Write<byte[]>(new byte[] { 1, 2 });

			medium.FinalizeWrite();

			medium.InitializeAppend();

			medium.Append<byte[]>(new byte[] { 3, 4 });

			medium.FinalizeAppend();

			var buffer = medium.Buffer;

			Assert.AreEqual(4, buffer.Length);
			Assert.AreEqual(new byte[] { 1, 2, 3, 4 }, buffer);
		}

		[Test]
		public void MemoryStream_BlockWrite_BlockRead_NonZeroOffset()
		{
			var medium = persistenceFactory.BuildMemoryStreamMedium();

			medium.InitializeWrite();

			medium.Write<byte[]>(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0 });

			// Write a block at offset 4
			medium.WriteBlock<byte[]>(
				new byte[] { 9, 9 },
				blockOffset: 4,
				blockSize: 2,
				bufferRules: 0);

			medium.FinalizeWrite();

			// Read the block back
			medium.InitializeRead();

			Assert.IsTrue(medium.ReadBlock<byte[]>(
				out var window,
				blockOffset: 4,
				blockSize: 2,
				bufferRules: 0));

			Assert.AreEqual(new byte[] { 9, 9 }, window);

			// Full content
			var buffer = medium.Buffer;

			Assert.AreEqual(new byte[] { 0, 0, 0, 0, 9, 9, 0, 0 }, buffer);

			medium.FinalizeRead();
		}

		[Test]
		public void CachedString_RoundTrips()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			Assert.IsTrue(medium.Write<string>("hello"));

			Assert.IsTrue(medium.Read<string>(out var readBack));

			Assert.AreEqual("hello", readBack);
		}

		[Test]
		public void CachedBytes_Append_Concatenates()
		{
			var medium = persistenceFactory.BuildCachedBytesMedium();

			medium.Write<byte[]>(new byte[] { 1, 2 });

			medium.Append<byte[]>(new byte[] { 3 });

			Assert.IsTrue(medium.Read<byte[]>(out var readBack));

			Assert.AreEqual(new byte[] { 1, 2, 3 }, readBack);
		}

		[Test]
		public void StringMedium_BlockOp_FailsDocumented()
		{
			string held = string.Empty;

			var medium = persistenceFactory.BuildStringMedium(
				() => held,
				v => held = v);

			// String mediums reject block operations (Stage 5 decision 3)
			Assert.IsFalse(
				medium.AllowsType(typeof(byte[])),
				"String medium should not accept byte[] (block ops are byte-window based)");
		}
	}
}
