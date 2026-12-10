using System.IO;
using System.Text;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	[TestFixture]
	public class ChecksumVerifierTests
	{
		// Well-known digests of "abc".
		private const string AbcSha256 = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
		private const string AbcMd5 = "900150983cd24fb0d6963f7d28e17f72";
		private const string AbcSha1 = "a9993e364706816aba3e25717850c26c9cd0d89d";

		[Test]
		public void KnownVectors_Match()
		{
			byte[] abc = Encoding.ASCII.GetBytes("abc");

			Assert.AreEqual(AbcSha256, ChecksumVerifier.ComputeChecksum(abc, EChecksumType.Sha256));
			Assert.AreEqual(AbcMd5, ChecksumVerifier.ComputeChecksum(abc, EChecksumType.Md5));
			Assert.AreEqual(AbcSha1, ChecksumVerifier.ComputeChecksum(abc, EChecksumType.Sha1));
		}

		[Test]
		public void StreamingFileHash_MatchesBufferHash()
		{
			using (var scope = new TempScope())
			{
				string file = scope.File("data.bin");

				byte[] payload = TempScope.Pattern(300_000); // > 128 KB read buffer

				File.WriteAllBytes(file, payload);

				string fromStream = ChecksumVerifier
					.ComputeChecksumAsync(file, EChecksumType.Sha256)
					.GetAwaiter().GetResult();

				string fromBuffer = ChecksumVerifier.ComputeChecksum(payload, EChecksumType.Sha256);

				Assert.AreEqual(fromBuffer, fromStream);
			}
		}

		[Test]
		public void VerifyFile_IsCaseInsensitive()
		{
			using (var scope = new TempScope())
			{
				string file = scope.File("data.bin");

				File.WriteAllBytes(file, Encoding.ASCII.GetBytes("abc"));

				Assert.IsTrue(
					ChecksumVerifier
						.VerifyFileAsync(file, EChecksumType.Sha256, AbcSha256.ToUpperInvariant())
						.GetAwaiter().GetResult(),
					"uppercase expected checksum matches");

				Assert.IsFalse(
					ChecksumVerifier
						.VerifyFileAsync(file, EChecksumType.Sha256, AbcMd5)
						.GetAwaiter().GetResult(),
					"wrong digest fails");
			}
		}

		[Test]
		public void None_AlwaysVerifies_AndComputesEmpty()
		{
			using (var scope = new TempScope())
			{
				string file = scope.File("data.bin");

				File.WriteAllBytes(file, Encoding.ASCII.GetBytes("abc"));

				Assert.AreEqual(
					string.Empty,
					ChecksumVerifier.ComputeChecksum(
						Encoding.ASCII.GetBytes("abc"), EChecksumType.None));

				Assert.IsTrue(
					ChecksumVerifier
						.VerifyFileAsync(file, EChecksumType.None, null)
						.GetAwaiter().GetResult());
			}
		}

		[Test]
		public void EmptyInput_ComputesEmpty()
		{
			Assert.AreEqual(string.Empty, ChecksumVerifier.ComputeChecksum(null, EChecksumType.Sha256));
			Assert.AreEqual(
				string.Empty,
				ChecksumVerifier.ComputeChecksum(new byte[0], EChecksumType.Sha256));
		}
	}
}
