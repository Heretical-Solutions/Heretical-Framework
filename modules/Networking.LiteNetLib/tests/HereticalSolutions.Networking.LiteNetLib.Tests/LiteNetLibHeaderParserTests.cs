using System;
using System.Text;

using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteNetLib.Tests
{
	[TestFixture]
	public class LiteNetLibHeaderParserTests
	{
		private LiteNetLibHeaderParser parser;

		[SetUp]
		public void SetUp()
		{
			parser = new LiteNetLibHeaderParser();
		}

		[Test]
		public void WriteThenParse_RoundTripsAsciiPacketId()
		{
			Span<byte> destination = new byte[32];

			int headerSize = parser.WriteHeader(destination, "PING");

			Assert.AreEqual(6, headerSize);

			Assert.That(
				parser.TryParsePacketId(destination, out string packetId, out int parsedHeaderSize),
				Is.True);

			Assert.AreEqual("PING", packetId);
			Assert.AreEqual(headerSize, parsedHeaderSize);
		}

		[Test]
		public void WriteThenParse_RoundTripsMultiByteUtf8PacketId()
		{
			const string packetId = "héllo-世界";

			Span<byte> destination = new byte[64];

			int headerSize = parser.WriteHeader(destination, packetId);

			int expectedBytes = Encoding.UTF8.GetByteCount(packetId);
			Assert.AreEqual(2 + expectedBytes, headerSize);

			Assert.That(
				parser.TryParsePacketId(destination, out string parsed, out int parsedHeaderSize),
				Is.True);

			Assert.AreEqual(packetId, parsed);
			Assert.AreEqual(headerSize, parsedHeaderSize);
		}

		[Test]
		public void WriteHeader_EmptyPacketId_WritesTwoByteHeader()
		{
			Span<byte> destination = new byte[8];

			int headerSize = parser.WriteHeader(destination, string.Empty);

			Assert.AreEqual(2, headerSize);

			Assert.That(
				parser.TryParsePacketId(destination, out string packetId, out int parsedHeaderSize),
				Is.True);

			Assert.AreEqual(string.Empty, packetId);
			Assert.AreEqual(2, parsedHeaderSize);
		}

		[Test]
		public void TryParsePacketId_EmptySpan_ReturnsFalse()
		{
			Assert.That(
				parser.TryParsePacketId(ReadOnlySpan<byte>.Empty, out string packetId, out int headerSize),
				Is.False);

			Assert.IsNull(packetId);
			Assert.AreEqual(0, headerSize);
		}

		[Test]
		public void TryParsePacketId_SingleByteSpan_ReturnsFalse()
		{
			Span<byte> oneByte = new byte[1];

			Assert.That(
				parser.TryParsePacketId(oneByte, out _, out int headerSize),
				Is.False);

			Assert.AreEqual(0, headerSize);
		}

		[Test]
		public void TryParsePacketId_DeclaredLengthExceedsBuffer_ReturnsFalse()
		{
			Span<byte> buffer = new byte[64];

			parser.WriteHeader(buffer, "0123456789");

			Span<byte> truncated = buffer.Slice(0, 8);

			Assert.That(
				parser.TryParsePacketId(truncated, out _, out int headerSize),
				Is.False);

			Assert.AreEqual(0, headerSize);
		}

		[Test]
		public void TryParsePacketId_ExactlyHeaderSizedBuffer_Succeeds()
		{
			Span<byte> exact = new byte[6];

			parser.WriteHeader(exact, "PING");

			Assert.That(
				parser.TryParsePacketId(exact, out string packetId, out int headerSize),
				Is.True);

			Assert.AreEqual("PING", packetId);
			Assert.AreEqual(6, headerSize);
		}

		[Test]
		public void WriteHeader_DestinationTooSmall_ThrowsArgumentException()
		{
			Assert.Throws<ArgumentException>(
				() => parser.WriteHeader(new byte[3], "PING"));
		}

		[Test]
		public void WriteHeader_ExactlySizedDestination_Succeeds()
		{
			Span<byte> exact = new byte[6];

			int headerSize = parser.WriteHeader(exact, "PING");

			Assert.AreEqual(6, headerSize);
		}

		[Test]
		public void TryParsePacketId_IgnoresTrailingPayloadBytes()
		{
			Span<byte> buffer = new byte[16];

			int headerSize = parser.WriteHeader(buffer, "AUTH");

			Encoding.UTF8.GetBytes("payload").CopyTo(buffer.Slice(headerSize));

			Assert.That(
				parser.TryParsePacketId(buffer, out string packetId, out int parsedHeaderSize),
				Is.True);

			Assert.AreEqual("AUTH", packetId);
			Assert.AreEqual(headerSize, parsedHeaderSize);
		}
	}
}