using System;
using System.Security.Cryptography;
using System.Text;

using HereticalSolutions.AssetPipeline.Processing;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Sub-asset guid derivation tests: the MD5(parentGuid + "/" + subPath)
	/// derivation contract (deterministic and idempotent).
	/// </summary>
	[TestFixture]
	public class SubAssetGuidTests
	{
		[Test]
		public void Derive_MatchesReferenceAlgorithmExactly()
		{
			Guid parent = ArchiveTestHelpers.DeterministicGuid(42);

			string subPath = "hero_mesh";

			// The reference implementation: MD5 over UTF-8 bytes of
			// parentGuid.ToString("N") + "/" + subPath, the hash bytes
			// interpreted directly as a guid.
			Guid expected;

			using (MD5 md5 = MD5.Create())
			{
				byte[] hash = md5.ComputeHash(
					Encoding.UTF8.GetBytes(parent.ToString("N") + "/" + subPath));

				expected = new Guid(hash);
			}

			Guid actual = SubAssetGuid.Derive(parent, subPath);

			Assert.AreEqual(expected, actual);
		}

		[Test]
		public void Derive_IsDeterministic_AndDistinctPerSubPath()
		{
			Guid parent = ArchiveTestHelpers.DeterministicGuid(7);

			Guid a1 = SubAssetGuid.Derive(parent, "mesh_a");
			Guid a2 = SubAssetGuid.Derive(parent, "mesh_a");
			Guid b = SubAssetGuid.Derive(parent, "mesh_b");

			Assert.AreEqual(a1, a2);
			Assert.AreNotEqual(a1, b);

			Guid otherParent = ArchiveTestHelpers.DeterministicGuid(8);

			Assert.AreNotEqual(a1, SubAssetGuid.Derive(otherParent, "mesh_a"));
		}

		[Test]
		public void Derive_NullSubPath_Throws()
		{
			Assert.Throws<ArgumentNullException>(
				() => SubAssetGuid.Derive(ArchiveTestHelpers.DeterministicGuid(1), null));
		}
	}
}
