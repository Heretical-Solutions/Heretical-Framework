using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg.Tests
{
	/// <summary>
	/// Manifest-model behaviour plus consistency between the committed
	/// <c>content/ffmpeg-manifest.json</c> and the runtime constants: the pinned
	/// ABI majors, the installable RID set, the archive types, and the encoder
	/// probe table (required/optional/GPL-must-be-absent) that the runtime
	/// validation enforces.
	/// </summary>
	[TestFixture]
	public sealed class FFmpegManifestTests
	{
		private static FFmpegManifest DeserializeCommittedManifest()
		{
			string json = File.ReadAllText(RepoLocator.CommittedManifestPath);

			FFmpegManifest manifest = JsonSerializer.Deserialize<FFmpegManifest>(
				json, new JsonSerializerOptions { IncludeFields = true });

			Assert.That(manifest, Is.Not.Null);
			return manifest;
		}

		[Test]
		public void TryGetRid_ReturnsFalse_ForAMissingRid()
		{
			var manifest = new FFmpegManifest();

			Assert.That(manifest.TryGetRid("win-x64", out _), Is.False);
		}

		[Test]
		public void TryGetRid_ReturnsFalse_ForAnEntryWithNullFiles()
		{
			var manifest = new FFmpegManifest();
			manifest.rids["win-x64"] = new FFmpegRidEntry { files = null };

			Assert.That(manifest.TryGetRid("win-x64", out _), Is.False);
		}

		[Test]
		public void IsInstallable_RequiresSourceUrlAndFiles()
		{
			Assert.That(new FFmpegRidEntry().IsInstallable, Is.False);

			Assert.That(
				new FFmpegRidEntry { source = new FFmpegSource { url = "https://example.invalid/a.zip" } }.IsInstallable,
				Is.False);

			Assert.That(
				new FFmpegRidEntry
				{
					source = new FFmpegSource { url = "https://example.invalid/a.zip" },
					files = new List<FFmpegFileEntry>(),
				}.IsInstallable,
				Is.False);

			Assert.That(
				new FFmpegRidEntry
				{
					source = new FFmpegSource { url = "https://example.invalid/a.zip" },
					files = new List<FFmpegFileEntry> { new FFmpegFileEntry { path = "a.dll", sha256 = "abc" } },
				}.IsInstallable,
				Is.True);
		}

		[Test]
		public void CommittedManifest_Deserializes_AndMatchesTheRuntimeAbi()
		{
			FFmpegManifest manifest = DeserializeCommittedManifest();
			FFmpegLibraryVersions expected = FFmpegEnvironment.ExpectedAbi;

			Assert.That(manifest.schemaVersion, Is.EqualTo(1));
			Assert.That(manifest.expectedAbi.avcodec, Is.EqualTo(FFmpegLibraryVersions.MajorOf(expected.AvCodec)));
			Assert.That(manifest.expectedAbi.avformat, Is.EqualTo(FFmpegLibraryVersions.MajorOf(expected.AvFormat)));
			Assert.That(manifest.expectedAbi.avutil, Is.EqualTo(FFmpegLibraryVersions.MajorOf(expected.AvUtil)));
			Assert.That(manifest.expectedAbi.swscale, Is.EqualTo(FFmpegLibraryVersions.MajorOf(expected.SwScale)));
			Assert.That(manifest.expectedAbi.swresample, Is.EqualTo(FFmpegLibraryVersions.MajorOf(expected.SwResample)));
			Assert.That(manifest.expectedAbi.avcodec, Is.EqualTo(62));
			Assert.That(manifest.expectedAbi.swresample, Is.EqualTo(6));
		}

		[Test]
		public void CommittedManifest_CoversThePinnedRidSet()
		{
			FFmpegManifest manifest = DeserializeCommittedManifest();

			Assert.That(manifest.rids.Count, Is.EqualTo(4));
			CollectionAssert.AreEquivalent(
				new[] { "win-x64", "linux-x64", "osx-arm64", "osx-x64" },
				new List<string>(manifest.rids.Keys));

			FFmpegRidEntry win = manifest.rids["win-x64"];
			FFmpegRidEntry linux = manifest.rids["linux-x64"];

			Assert.That(win.IsInstallable, Is.True);
			Assert.That(win.source.archiveType, Is.EqualTo("zip"));
			Assert.That(win.destDir, Is.EqualTo("win-x64"));
			Assert.That(win.files.Count, Is.GreaterThan(0));
			foreach (FFmpegFileEntry file in win.files)
			{
				Assert.That(file.path, Does.Contain(".dll"));
				Assert.That(file.path.IndexOf('/'), Is.EqualTo(-1));
			}

			Assert.That(linux.IsInstallable, Is.True);
			Assert.That(linux.source.archiveType, Is.EqualTo("tar.xz"));
			foreach (FFmpegFileEntry file in linux.files)
			{
				Assert.That(file.path.StartsWith("lib/"), Is.True);
			}

			foreach (string rid in new[] { "osx-arm64", "osx-x64" })
			{
				FFmpegRidEntry osx = manifest.rids[rid];
				Assert.That(osx.status, Is.EqualTo("pending"));
				Assert.That(osx.IsInstallable, Is.False);
			}
		}

		[Test]
		public void CommittedManifest_EncoderProbes_MatchTheGplAbsenceContract()
		{
			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(RepoLocator.CommittedManifestPath));

			JsonElement probes = document.RootElement
				.GetProperty("encoders")
				.GetProperty("probes");

			var required = new HashSet<string>();
			var optional = new HashSet<string>();
			var mustBeAbsent = new HashSet<string>();

			foreach (JsonElement probe in probes.EnumerateArray())
			{
				string name = probe.GetProperty("name").GetString();
				bool isRequired = probe.GetProperty("required").GetBoolean();
				bool expectAbsent = probe.TryGetProperty("expectAbsent", out JsonElement absent) && absent.GetBoolean();

				if (expectAbsent)
				{
					mustBeAbsent.Add(name);
					string license = probe.GetProperty("license").GetString();
					Assert.That(license, Does.Contain("GPL"));
				}
				else if (isRequired)
				{
					required.Add(name);
				}
				else
				{
					optional.Add(name);
				}
			}

			CollectionAssert.AreEqual(new[] { "libvpx-vp9" }, new List<string>(required));
			CollectionAssert.AreEquivalent(
				new[] { "libsvtav1", "libopenh264" }, new List<string>(optional));
			CollectionAssert.AreEquivalent(
				new[] { "libx264", "libx265" }, new List<string>(mustBeAbsent));
		}
	}
}