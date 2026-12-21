using System;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Tracking;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Tracking.Tests
{
	/// <summary>
	/// Content-hashing characterization: known SHA-256 vectors, the
	/// lowercase-hex shape, and file/stream/array agreement over the same
	/// content.
	/// </summary>
	[TestFixture]
	public class AssetHasherTests
	{
		private const string EmptyHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

		private const string AbcHash = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

		[Test]
		public void ComputeHash_KnownVector_EmptyContent()
		{
			Assert.AreEqual(EmptyHash, AssetHasher.ComputeHash(new byte[0]));
		}

		[Test]
		public void ComputeHash_KnownVector_Ascii()
		{
			Assert.AreEqual(AbcHash, AssetHasher.ComputeHash(Encoding.ASCII.GetBytes("abc")));
		}

		[Test]
		public void ComputeHash_FileStreamAndArray_Agree()
		{
			string tempFile = Path.Combine(Path.GetTempPath(), "aphash_" + Guid.NewGuid().ToString("N"));

			try
			{
				byte[] content = Encoding.UTF8.GetBytes("shared content");

				File.WriteAllBytes(tempFile, content);

				string fromFile = AssetHasher.ComputeHash(tempFile);

				string fromStream;

				using (FileStream stream = File.OpenRead(tempFile))
					fromStream = AssetHasher.ComputeHash(stream);

				string fromArray = AssetHasher.ComputeHash(content);

				Assert.AreEqual(fromFile, fromStream);
				Assert.AreEqual(fromFile, fromArray);
			}
			finally
			{
				if (File.Exists(tempFile))
					File.Delete(tempFile);
			}
		}

		[Test]
		public void ComputeHash_LowercaseHex64()
		{
			string hash = AssetHasher.ComputeHash(Encoding.UTF8.GetBytes("shape"));

			Assert.AreEqual(64, hash.Length);

			foreach (char c in hash)
			{
				Assert.IsTrue(
					(c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'),
					"non-lowercase-hex character: " + c);
			}
		}
	}
}