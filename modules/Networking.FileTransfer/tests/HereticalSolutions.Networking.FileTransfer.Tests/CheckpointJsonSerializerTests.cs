using System;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	[TestFixture]
	public class CheckpointJsonSerializerTests
	{
		private static TransferCheckpoint SampleCheckpoint()
		{
			var checkpoint = new TransferCheckpoint
			{
				Url = "https://example.com/file.bin?x=1&y=\"quoted\"",
				ResolvedUrl = "https://cdn.example.com/file.bin",
				DestinationPath = "/tmp/some dir/ файл.bin",
				Mode = EAcquisitionMode.RangeDiscovery,
				TotalBytes = 10 * 1024 * 1024 + 13,
				DiscoveryComplete = true,
				ExpectedChecksum = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
				ChecksumType = EChecksumType.Sha256,
				CreatedUtc = new DateTimeOffset(2026, 9, 28, 12, 30, 45, 123, TimeSpan.Zero),
				UpdatedUtc = new DateTimeOffset(2026, 9, 28, 12, 31, 0, 456, TimeSpan.Zero)
			};

			checkpoint.Chunks.Add(new CheckpointChunkEntry(0, 4_194_303, true));
			checkpoint.Chunks.Add(new CheckpointChunkEntry(4_194_304, 8_388_607, true));
			checkpoint.Chunks.Add(new CheckpointChunkEntry(8_388_608, 10 * 1024 * 1024 + 12, false));

			return checkpoint;
		}

		private static void AssertEquivalent(
			TransferCheckpoint expected,
			TransferCheckpoint actual)
		{
			Assert.AreEqual(expected.Version, actual.Version, "version");
			Assert.AreEqual(expected.Url, actual.Url, "url");
			Assert.AreEqual(expected.ResolvedUrl, actual.ResolvedUrl, "resolvedUrl");
			Assert.AreEqual(expected.DestinationPath, actual.DestinationPath, "destinationPath");
			Assert.AreEqual(expected.Mode, actual.Mode, "mode");
			Assert.AreEqual(expected.TotalBytes, actual.TotalBytes, "totalBytes");
			Assert.AreEqual(expected.DiscoveryComplete, actual.DiscoveryComplete, "discoveryComplete");
			Assert.AreEqual(expected.ExpectedChecksum, actual.ExpectedChecksum, "expectedChecksum");
			Assert.AreEqual(expected.ChecksumType, actual.ChecksumType, "checksumType");
			Assert.AreEqual(expected.CreatedUtc, actual.CreatedUtc, "createdUtc");
			Assert.AreEqual(expected.UpdatedUtc, actual.UpdatedUtc, "updatedUtc");
			Assert.AreEqual(expected.Chunks.Count, actual.Chunks.Count, "chunk count");

			for (int i = 0; i < expected.Chunks.Count; i++)
			{
				Assert.AreEqual(expected.Chunks[i].Start, actual.Chunks[i].Start, $"chunk {i} start");
				Assert.AreEqual(expected.Chunks[i].End, actual.Chunks[i].End, $"chunk {i} end");
				Assert.AreEqual(expected.Chunks[i].Written, actual.Chunks[i].Written, $"chunk {i} written");
			}
		}

		[Test]
		public void RoundTrip_AllFields_IncludingEscapesAndNonAscii()
		{
			var serializer = new CheckpointJsonSerializer();

			TransferCheckpoint original = SampleCheckpoint();

			// Include control characters in a string field.
			original.Url += '\n' + '\t' + '\\' + '"';

			string text = serializer.Serialize(original);

			TransferCheckpoint restored = serializer.Deserialize(text);

			AssertEquivalent(original, restored);
		}

		[Test]
		public void RoundTrip_NullOptionals_AndEmptyChunkList()
		{
			var serializer = new CheckpointJsonSerializer();

			var original = new TransferCheckpoint
			{
				Url = "https://example.com/",
				ResolvedUrl = null,
				DestinationPath = "/tmp/x",
				Mode = EAcquisitionMode.KnownSize,
				TotalBytes = 0,
				DiscoveryComplete = false,
				ExpectedChecksum = null,
				ChecksumType = EChecksumType.None,
				CreatedUtc = DateTimeOffset.UnixEpoch,
				UpdatedUtc = DateTimeOffset.UnixEpoch
			};

			TransferCheckpoint restored = serializer.Deserialize(serializer.Serialize(original));

			AssertEquivalent(original, restored);
		}

		[Test]
		public void Serialize_IsDeterministic()
		{
			var serializer = new CheckpointJsonSerializer();

			TransferCheckpoint checkpoint = SampleCheckpoint();

			string first = serializer.Serialize(checkpoint);
			string second = serializer.Serialize(checkpoint);

			Assert.AreEqual(first, second);
		}

		[Test]
		public void Serialize_MatchesSpecFieldOrderAndNames()
		{
			var serializer = new CheckpointJsonSerializer();

			TransferCheckpoint checkpoint = SampleCheckpoint();

			string text = serializer.Serialize(checkpoint);

			// Fixed order per spec §7 schema.
			int version = text.IndexOf("\"version\":", StringComparison.Ordinal);
			int url = text.IndexOf("\"url\":", StringComparison.Ordinal);
			int resolved = text.IndexOf("\"resolvedUrl\":", StringComparison.Ordinal);
			int destination = text.IndexOf("\"destinationPath\":", StringComparison.Ordinal);
			int mode = text.IndexOf("\"mode\":", StringComparison.Ordinal);
			int total = text.IndexOf("\"totalBytes\":", StringComparison.Ordinal);
			int discovery = text.IndexOf("\"discoveryComplete\":", StringComparison.Ordinal);
			int checksum = text.IndexOf("\"expectedChecksum\":", StringComparison.Ordinal);
			int checksumType = text.IndexOf("\"checksumType\":", StringComparison.Ordinal);
			int created = text.IndexOf("\"createdUtc\":", StringComparison.Ordinal);
			int updated = text.IndexOf("\"updatedUtc\":", StringComparison.Ordinal);
			int chunks = text.IndexOf("\"chunks\":[", StringComparison.Ordinal);

			Assert.IsTrue(
				0 <= version && version < url && url < resolved && resolved < destination
				&& destination < mode && mode < total && total < discovery
				&& discovery < checksum && checksum < checksumType
				&& checksumType < created && created < updated && updated < chunks,
				"field order: " + text);
		}

		[Test]
		public void Deserialize_IgnoresUnknownFields()
		{
			var serializer = new CheckpointJsonSerializer();

			TransferCheckpoint original = SampleCheckpoint();

			string text = serializer.Serialize(original);

			// Inject unknown fields at root and inside a chunk entry.
			string tampered = text.Replace(
				"{\"version\":",
				"{\"futureField\":\"hello\",\"version\":");

			tampered = tampered.Replace(
				"{\"start\":",
				"{\"unknownChunkField\":123,\"start\":");

			TransferCheckpoint restored = serializer.Deserialize(tampered);

			AssertEquivalent(original, restored);
		}

		[Test]
		public void Deserialize_RejectsUnsupportedVersion()
		{
			var serializer = new CheckpointJsonSerializer();

			string text = serializer.Serialize(SampleCheckpoint());

			string tampered = text.Replace(
				"\"version\":2",
				"\"version\":99");

			var exception = Assert.Throws<CheckpointVersionException>(
				() => serializer.Deserialize(tampered));

			Assert.AreEqual(99, exception.FoundVersion);
			Assert.AreEqual(TransferCheckpoint.CurrentVersion, exception.ExpectedVersion);
		}

		[Test]
		public void Deserialize_RejectsMalformedAndMissingFields()
		{
			var serializer = new CheckpointJsonSerializer();

			Assert.Throws<CheckpointSerializationException>(
				() => serializer.Deserialize("{\"version\":2,\"url\":"),
				"truncated");

			Assert.Throws<CheckpointSerializationException>(
				() => serializer.Deserialize(string.Empty),
				"empty");

			Assert.Throws<CheckpointSerializationException>(
				() => serializer.Deserialize("not json at all"),
				"garbage");

			string missingUrl = serializer
				.Serialize(SampleCheckpoint())
				.Replace(
					"\"url\":\"https://example.com/file.bin?x=1&y=\\\"quoted\\\"\",",
					string.Empty);

			Assert.Throws<CheckpointSerializationException>(
				() => serializer.Deserialize(missingUrl),
				"missing required field");
		}

		[Test]
		public void Deserialize_RejectsStreamModeCheckpoints()
		{
			var serializer = new CheckpointJsonSerializer();

			var checkpoint = SampleCheckpoint();
			checkpoint.Mode = EAcquisitionMode.Stream;

			string text = serializer.Serialize(checkpoint);

			Assert.Throws<CheckpointSerializationException>(
				() => serializer.Deserialize(text),
				"Stream-mode transfers are never checkpointed (spec §7)");
		}

		[Test]
		public void Deserialize_RejectsInconsistentChunkRanges()
		{
			var serializer = new CheckpointJsonSerializer();

			var checkpoint = SampleCheckpoint();
			checkpoint.Chunks.Clear();
			checkpoint.Chunks.Add(new CheckpointChunkEntry(500, 100, true));

			Assert.Throws<CheckpointSerializationException>(
				() => serializer.Deserialize(serializer.Serialize(checkpoint)),
				"end < start");
		}
	}
}
