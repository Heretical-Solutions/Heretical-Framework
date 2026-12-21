using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg.Tests
{
	/// <summary>
	/// Bootstrapper file logic exercised headlessly: verification (missing /
	/// corrupt / intact) against synthetic manifests, and a full install over a
	/// pre-seeded cached archive so the extract-verify path runs without any
	/// network access. The download path itself and the real pinned bundle are
	/// owner-gated; see the module dossier.
	/// </summary>
	[TestFixture]
	public sealed class FFmpegBootstrapperTests
	{
		private string tempRoot;
		private string pluginsRoot;

		[SetUp]
		public void SetUp()
		{
			tempRoot = Path.Combine(Path.GetTempPath(), "screenrec-ffmpeg-tests-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempRoot);
			pluginsRoot = Path.Combine(tempRoot, "Plugins", "FFmpeg");
		}

		[TearDown]
		public void TearDown()
		{
			Directory.Delete(tempRoot, recursive: true);
		}

		private static string Sha256(string content)
		{
			using (var sha = SHA256.Create())
			{
				byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(content));
				var sb = new StringBuilder(hash.Length * 2);
				foreach (byte b in hash)
				{
					sb.Append(b.ToString("x2"));
				}
				return sb.ToString();
			}
		}

		private static FFmpegManifest ManifestWith(string rid, string destDir, params (string path, string sha256)[] files)
		{
			var manifest = new FFmpegManifest();
			var entry = new FFmpegRidEntry
			{
				source = new FFmpegSource
				{
					url = "https://example.invalid/never-fetched.zip",
					archiveSha256 = "0000000000000000000000000000000000000000000000000000000000000000",
					archiveType = "zip",
					bundle = "synthetic-bundle",
				},
				destDir = destDir,
				files = files.Select(f => new FFmpegFileEntry { path = f.path, sha256 = f.sha256 }).ToList(),
			};
			manifest.rids[rid] = entry;
			return manifest;
		}

		[Test]
		public void Constructor_RejectsAnEmptyPluginsRoot()
		{
			Assert.Throws<ArgumentException>(() => new FFmpegBootstrapper(string.Empty));
			Assert.Throws<ArgumentException>(() => new FFmpegBootstrapper(null));
		}

		[Test]
		public void Constructor_AcceptsANullLogger()
		{
			var bootstrapper = new FFmpegBootstrapper(pluginsRoot, null);
			Assert.That(bootstrapper, Is.Not.Null);
		}

		[Test]
		public void VerifyInstalled_ReportsAnError_ForAnUnknownRid()
		{
			var bootstrapper = new FFmpegBootstrapper(pluginsRoot, null);

			FFmpegBootstrapResult result = bootstrapper.VerifyInstalled(new FFmpegManifest(), "win-x64");

			Assert.That(result.Success, Is.False);
			Assert.That(result.Error, Does.Contain("win-x64"));
			Assert.That(result.Missing, Is.Empty);
			Assert.That(result.Corrupt, Is.Empty);
		}

		[Test]
		public void VerifyInstalled_ReportsAnError_ForANonInstallableEntry()
		{
			var manifest = new FFmpegManifest();
			manifest.rids["win-x64"] = new FFmpegRidEntry { source = null, files = new List<FFmpegFileEntry>() };

			var bootstrapper = new FFmpegBootstrapper(pluginsRoot, null);
			FFmpegBootstrapResult result = bootstrapper.VerifyInstalled(manifest, "win-x64");

			Assert.That(result.Success, Is.False);
			Assert.That(result.Error, Does.Contain("No installable manifest entry"));
		}

		[Test]
		public void VerifyInstalled_DetectsMissingAndCorruptFiles()
		{
			const string alpha = "alpha-bytes";
			const string beta = "beta-bytes";

			var manifest = ManifestWith(
				"wintest",
				"wintest",
				("avcodec-test.dll", Sha256(alpha)),
				("avformat-test.dll", Sha256(beta)));

			string ridDir = Path.Combine(pluginsRoot, "wintest");
			Directory.CreateDirectory(ridDir);
			File.WriteAllText(Path.Combine(ridDir, "avcodec-test.dll"), "wrong-content");

			var bootstrapper = new FFmpegBootstrapper(pluginsRoot, null);

			FFmpegBootstrapResult corruptAndMissing = bootstrapper.VerifyInstalled(manifest, "wintest");
			Assert.That(corruptAndMissing.Success, Is.False);
			CollectionAssert.AreEqual(new[] { "avformat-test.dll" }, corruptAndMissing.Missing);
			CollectionAssert.AreEqual(new[] { "avcodec-test.dll" }, corruptAndMissing.Corrupt);

			File.WriteAllText(Path.Combine(ridDir, "avcodec-test.dll"), alpha);
			File.WriteAllText(Path.Combine(ridDir, "avformat-test.dll"), beta);

			FFmpegBootstrapResult intact = bootstrapper.VerifyInstalled(manifest, "wintest");
			Assert.That(intact.Success, Is.True);
			Assert.That(intact.Missing, Is.Empty);
			Assert.That(intact.Corrupt, Is.Empty);
		}

		[Test]
		public async Task InstallAsync_ExtractsAVerifiedZip_FromASeedArchive_WithoutNetwork()
		{
			const string alpha = "alpha-bytes";
			const string beta = "beta-bytes";

			// Build a synthetic bundle zip: the manifest-tracked files plus an
			// untracked entry that must NOT be extracted.
			string zipPath = Path.Combine(tempRoot, "synthetic-bundle.zip");
			using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
			{
				AddEntry(archive, "synthetic-bundle/bin/avcodec-test.dll", alpha);
				AddEntry(archive, "synthetic-bundle/bin/avformat-test.dll", beta);
				AddEntry(archive, "synthetic-bundle/readme.txt", "untracked");
			}

			string archiveSha256 = ComputeFileSha256(zipPath);

			var manifest = ManifestWith(
				"wintest",
				"wintest",
				("avcodec-test.dll", Sha256(alpha)),
				("avformat-test.dll", Sha256(beta)));
			manifest.rids["wintest"].source.archiveSha256 = archiveSha256;

			// Pre-seed the cached archive at the exact path the bootstrapper
			// expects, so EnsureArchiveAsync skips the download (no network).
			string cachedArchive = Path.Combine(
				Path.GetTempPath(),
				$"ffmpeg_wintest_{archiveSha256.Substring(0, 12)}.zip");
			File.Move(zipPath, cachedArchive);

			try
			{
				var bootstrapper = new FFmpegBootstrapper(pluginsRoot, null);
				FFmpegBootstrapResult result = await bootstrapper.InstallAsync(manifest, "wintest");

				Assert.That(result.Error, Is.Null.Or.Empty);
				Assert.That(result.Success, Is.True);
				CollectionAssert.AreEquivalent(
					new[] { "avcodec-test.dll", "avformat-test.dll" }, result.Installed);

				string ridDir = Path.Combine(pluginsRoot, "wintest");
				Assert.That(File.ReadAllText(Path.Combine(ridDir, "avcodec-test.dll")), Is.EqualTo(alpha));
				Assert.That(File.ReadAllText(Path.Combine(ridDir, "avformat-test.dll")), Is.EqualTo(beta));
				Assert.That(File.Exists(Path.Combine(ridDir, "readme.txt")), Is.False);
			}
			finally
			{
				if (File.Exists(cachedArchive))
				{
					File.Delete(cachedArchive);
				}
			}
		}

		[Test]
		public async Task InstallAsync_RejectsAnUnsupportedArchiveType()
		{
			var manifest = ManifestWith("linetest", "linetest", ("lib/libtest.so.1", Sha256("x")));
			manifest.rids["linetest"].source.archiveType = "tar.xz";
			manifest.rids["linetest"].source.archiveSha256 = Sha256("fake-archive-content");

			string cachedArchive = Path.Combine(
				Path.GetTempPath(),
				$"ffmpeg_linetest_{Sha256("fake-archive-content").Substring(0, 12)}.tarxz");
			File.WriteAllText(cachedArchive, "fake-archive-content");

			try
			{
				var bootstrapper = new FFmpegBootstrapper(pluginsRoot, null);
				FFmpegBootstrapResult result = await bootstrapper.InstallAsync(manifest, "linetest");

				Assert.That(result.Success, Is.False);
				Assert.That(result.Error, Does.Contain("tar.xz"));
				Assert.That(result.Error, Does.Contain("not supported"));
			}
			finally
			{
				File.Delete(cachedArchive);
			}
		}

		private static void AddEntry(ZipArchive archive, string entryName, string content)
		{
			ZipArchiveEntry entry = archive.CreateEntry(entryName);
			using Stream stream = entry.Open();
			stream.Write(System.Text.Encoding.UTF8.GetBytes(content));
		}

		private static string ComputeFileSha256(string path)
		{
			using (var sha = SHA256.Create())
			using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
			{
				byte[] hash = sha.ComputeHash(stream);
				var sb = new StringBuilder(hash.Length * 2);
				foreach (byte b in hash)
				{
					sb.Append(b.ToString("x2"));
				}
				return sb.ToString();
			}
		}
	}
}