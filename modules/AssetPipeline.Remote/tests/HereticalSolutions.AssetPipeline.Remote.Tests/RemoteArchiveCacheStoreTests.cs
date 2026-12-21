using System;
using System.IO;

using HereticalSolutions.AssetPipeline.Remote;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Remote.Tests
{
	/// <summary>
	/// Cache-store unit tests (no listener needed): index persistence,
	/// expectation binding, size-mismatch eviction, JSON escape round-trip.
	/// </summary>
	[TestFixture]
	public class RemoteArchiveCacheStoreTests
	{
		private string _tempRoot;

		[SetUp]
		public void SetUp()
		{
			_tempRoot = Path.Combine(
				Path.GetTempPath(),
				"ap3-cache-tests-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(_tempRoot);
		}

		[TearDown]
		public void TearDown()
		{
			try
			{
				if (Directory.Exists(_tempRoot))
					Directory.Delete(_tempRoot, true);
			}
			catch
			{
				// Best-effort cleanup.
			}
		}

		[Test]
		public void Index_PersistsAcrossInstances_AndSurvivesReload()
		{
			string url = "http://example.com/archive.ap3";

			string localFileName = RemoteArchiveCacheStore.ComputeLocalFileName(url);

			// Seed the cached file so the size check passes.
			File.WriteAllBytes(Path.Combine(_tempRoot, localFileName), new byte[1234]);

			var first = new RemoteArchiveCacheStore(_tempRoot);

			first.Load();

			first.RecordCompleted(
				url, localFileName, 1234, "deadbeef", "Sha256", null, null);

			// A fresh instance over the same directory sees the entry.
			var second = new RemoteArchiveCacheStore(_tempRoot);

			second.Load();

			string hit = second.TryGetVerifiedLocalCopy(url, null, null);

			Assert.IsNotNull(hit);
			Assert.AreEqual(Path.Combine(_tempRoot, localFileName), hit);
		}

		[Test]
		public void Index_ExpectationMismatch_IsNotReused()
		{
			string url = "http://example.com/pinned.ap3";

			string localFileName = RemoteArchiveCacheStore.ComputeLocalFileName(url);

			File.WriteAllBytes(Path.Combine(_tempRoot, localFileName), new byte[10]);

			var store = new RemoteArchiveCacheStore(_tempRoot);

			store.Load();

			store.RecordCompleted(
				url, localFileName, 10, "aaaa", "Sha256", "aaaa", "Sha256");

			// Same expectation: hit.
			Assert.IsNotNull(store.TryGetVerifiedLocalCopy(url, "aaaa", "Sha256"));

			// No expectation: hit (TOFU-compatible).
			Assert.IsNotNull(store.TryGetVerifiedLocalCopy(url, null, null));

			// Different expectation: miss + eviction (the file is deleted).
			Assert.IsNull(store.TryGetVerifiedLocalCopy(url, "bbbb", "Sha256"));

			Assert.IsFalse(File.Exists(Path.Combine(_tempRoot, localFileName)));

			// The entry is gone for good.
			Assert.IsNull(store.TryGetVerifiedLocalCopy(url, null, null));
		}

		[Test]
		public void Index_TofuEntry_DoesNotSatisfyPinnedExpectation()
		{
			string url = "http://example.com/tofu.ap3";

			string localFileName = RemoteArchiveCacheStore.ComputeLocalFileName(url);

			File.WriteAllBytes(Path.Combine(_tempRoot, localFileName), new byte[10]);

			var store = new RemoteArchiveCacheStore(_tempRoot);

			store.Load();

			// Recorded without a host-pinned expectation (trust-on-first-use).
			store.RecordCompleted(url, localFileName, 10, "aaaa", "Sha256", null, null);

			// A later pinned open must not silently reuse it.
			Assert.IsNull(store.TryGetVerifiedLocalCopy(url, "aaaa", "Sha256"));
		}

		[Test]
		public void Index_SizeMismatch_EvictsEntry()
		{
			string url = "http://example.com/truncated.ap3";

			string localFileName = RemoteArchiveCacheStore.ComputeLocalFileName(url);

			string filePath = Path.Combine(_tempRoot, localFileName);

			File.WriteAllBytes(filePath, new byte[10]);

			var store = new RemoteArchiveCacheStore(_tempRoot);

			store.Load();

			store.RecordCompleted(url, localFileName, 10, "aaaa", "Sha256", null, null);

			// Truncate the file: the size check must fail and evict the entry.
			File.WriteAllBytes(filePath, new byte[5]);

			Assert.IsNull(store.TryGetVerifiedLocalCopy(url, null, null));

			Assert.IsFalse(File.Exists(filePath), "Eviction must delete the stale file.");
		}

		[Test]
		public void Index_MalformedJson_IsQuarantinedAndCacheStartsEmpty()
		{
			File.WriteAllText(
				Path.Combine(_tempRoot, RemoteArchiveCacheStore.IndexFileName),
				"[1,2,");

			var store = new RemoteArchiveCacheStore(_tempRoot);

			Assert.Throws<RemoteCacheIndexException>(() => store.Load());

			// Quarantined aside; the original path is clear for a fresh index.
			Assert.IsFalse(
				File.Exists(Path.Combine(_tempRoot, RemoteArchiveCacheStore.IndexFileName)));

			Assert.AreEqual(
				1,
				Directory.GetFiles(_tempRoot, "cache-index.json.corrupt-*").Length);

			// The store is usable after the failed load.
			store.RecordCompleted(
				"http://example.com/a.ap3", "a.ap3cache", 1, "ff", "Sha256", null, null);
		}

		[Test]
		public void Json_EscapesSpecialCharacters_RoundTrip()
		{
			string nastyUrl = "http://example.com/a\"b\\c/d\ne\t€.ap3?x=1&y=\"quoted\"";

			string localFileName = RemoteArchiveCacheStore.ComputeLocalFileName(nastyUrl);

			File.WriteAllBytes(Path.Combine(_tempRoot, localFileName), new byte[7]);

			var first = new RemoteArchiveCacheStore(_tempRoot);

			first.Load();

			first.RecordCompleted(
				nastyUrl, localFileName, 7, "0123456789abcdef", "Sha256", null, null);

			var second = new RemoteArchiveCacheStore(_tempRoot);

			second.Load();

			Assert.IsNotNull(second.TryGetVerifiedLocalCopy(nastyUrl, null, null));
		}
	}
}
