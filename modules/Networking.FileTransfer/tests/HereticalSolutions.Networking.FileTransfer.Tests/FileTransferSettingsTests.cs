using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	[TestFixture]
	public class FileTransferSettingsTests
	{
		[Test]
		public void Defaults_MatchSpecSection6_WithD6ChecksumDefault()
		{
			var settings = new FileTransferSettings();

			Assert.AreEqual(4 * 1024 * 1024, settings.ChunkSizeBytes);
			Assert.AreEqual(4, settings.MaxChannels);
			Assert.AreEqual(128 * 1024, settings.IoBufferSize);
			Assert.AreEqual(3, settings.MaxChunkRetries);
			Assert.AreEqual(30_000, settings.MaxRetryDelayMs);
			Assert.AreEqual(15_000, settings.ConnectTimeoutMs);
			Assert.IsTrue(settings.AllowStreamFallback);
			Assert.IsTrue(settings.WriteCheckpoints);
			Assert.AreEqual(500, settings.CheckpointMinIntervalMs);

			// D6: SHA256 is the default; MD5 remains selectable; None available.
			Assert.AreEqual(EChecksumType.Sha256, settings.ChecksumType);
		}

		[Test]
		public void Md5_IsSelectable()
		{
			var settings = new FileTransferSettings { ChecksumType = EChecksumType.Md5 };

			Assert.AreEqual(EChecksumType.Md5, settings.ChecksumType);

			var request = new TransferRequest { ChecksumType = EChecksumType.Md5 };

			Assert.AreEqual(EChecksumType.Md5, request.ChecksumType);
		}

		[Test]
		public void TransferRequest_Defaults_MatchSpec()
		{
			var request = new TransferRequest();

			Assert.AreEqual(EChecksumType.Sha256, request.ChecksumType, "D6 default");
			Assert.IsTrue(request.AllowStreamFallback);
			Assert.IsNull(request.ExpectedChecksum);
			Assert.IsNull(request.Headers);
		}
	}
}
