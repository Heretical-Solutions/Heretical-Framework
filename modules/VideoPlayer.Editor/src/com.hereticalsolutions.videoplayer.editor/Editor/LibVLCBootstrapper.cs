using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.VideoPlayer.Editor
{
	/// <summary>
	/// Result of a bootstrapper operation; mirrors the FFmpeg bootstrapper's
	/// reporting shape.
	/// </summary>
	public sealed class LibVLCBootstrapResult
	{
		public readonly List<string> Installed = new List<string>();

		public readonly List<string> Verified = new List<string>();

		public readonly List<string> Missing = new List<string>();

		public readonly List<string> Errors = new List<string>();

		public bool Success => Errors.Count == 0 && Missing.Count == 0;

		public override string ToString()
		{
			return $"installed={Installed.Count} verified={Verified.Count} missing={Missing.Count} errors={Errors.Count}";
		}
	}

	/// <summary>
	/// Unity-independent LibVLC bootstrapper. Installs native libvlc binaries
	/// from the official VideoLAN NuGet packages (nupkg = zip; native payloads
	/// under <c>runtimes/&lt;rid&gt;/native/</c>) into
	/// <c>Assets/Plugins/libvlc/&lt;rid&gt;/</c>.
	///
	/// Linux is verify-only: no official VideoLAN NuGet ships Linux binaries, so
	/// the bootstrapper validates a system VLC install (libvlc.so.5 on the
	/// loader path) or a manually placed bundle instead of downloading.
	/// </summary>
	public sealed class LibVLCBootstrapper
	{
		private readonly string pluginsLibVLCPath;

		private readonly Action<string> log;

		public LibVLCBootstrapper(
			string pluginsLibVLCPath,
			Action<string> log = null)
		{
			this.pluginsLibVLCPath = pluginsLibVLCPath;

			this.log = log ?? (_ => { });
		}

		/// <summary>Verifies the current platform's libvlc binaries are present.</summary>
		public LibVLCBootstrapResult Verify(LibVLCManifest manifest, string rid)
		{
			var result = new LibVLCBootstrapResult();

			if (!manifest.TryGetExpectedFiles(rid, out var expected))
			{
				result.Errors.Add($"No expected-files entry for rid '{rid}' in the manifest.");

				return result;
			}

			// Linux: no bundled package — verify system install or manual bundle.
			if (!manifest.TryGetPackage(rid, out var package) || !package.IsInstallable)
			{
				VerifyLinuxFallback(expected, result);

				return result;
			}

			string ridDir = Path.Combine(pluginsLibVLCPath, rid);

			foreach (string fileName in expected)
			{
				string dest = Path.Combine(ridDir, fileName);

				if (File.Exists(dest))
				{
					result.Verified.Add(fileName);
				}
				else
				{
					result.Missing.Add(fileName);
				}
			}

			return result;
		}

		/// <summary>
		/// Downloads and extracts the platform's libvlc binaries. Linux throws —
		/// use <see cref="Verify"/> there (it validates the system/manual paths).
		/// </summary>
		public async Task<LibVLCBootstrapResult> InstallAsync(
			LibVLCManifest manifest,
			string rid,
			CancellationToken ct = default)
		{
			var result = new LibVLCBootstrapResult();

			if (!manifest.TryGetPackage(rid, out var package) || !package.IsInstallable)
			{
				result.Errors.Add(
					$"No installable NuGet package for rid '{rid}'. On Linux, install VLC " +
					"system-wide (libvlc.so.5) or place a manual bundle under the plugins folder.");

				return result;
			}

			if (!manifest.TryGetExpectedFiles(rid, out var expected))
			{
				result.Errors.Add($"No expected-files entry for rid '{rid}' in the manifest.");

				return result;
			}

			string ridDir = Path.Combine(pluginsLibVLCPath, rid);

			Directory.CreateDirectory(ridDir);

			string cacheDir = Path.Combine(Path.GetTempPath(), "videoplayer_libvlc");

			Directory.CreateDirectory(cacheDir);

			string archivePath = Path.Combine(
				cacheDir,
				$"{package.nugetId}.{package.version}.nupkg");

			await DownloadAsync(package, archivePath, ct).ConfigureAwait(false);

			Extract(package, archivePath, ridDir, result);

			return result;
		}

		private void VerifyLinuxFallback(List<string> expected, LibVLCBootstrapResult result)
		{
			// Path A: manually placed bundle in the plugins folder.
			string ridDir = Path.Combine(pluginsLibVLCPath, "linux-x64");

			bool bundlePresent = true;

			foreach (string fileName in expected)
			{
				if (File.Exists(Path.Combine(ridDir, fileName)))
					result.Verified.Add(fileName);
				else
					bundlePresent = false;
			}

			if (bundlePresent)
			{
				log("Manual linux-x64 bundle present.");

				return;
			}

			// Path B: system VLC on the loader path.
			result.Verified.Clear();

			string[] systemCandidates =
			{
				"/usr/lib/x86_64-linux-gnu/libvlc.so.5",
				"/usr/lib/libvlc.so.5",
				"/lib/x86_64-linux-gnu/libvlc.so.5",
			};

			foreach (var candidate in systemCandidates)
			{
				if (File.Exists(candidate))
				{
					result.Verified.Add($"system: {candidate}");

					log($"System VLC found: {candidate}");

					return;
				}
			}

			result.Missing.Add(
				"libvlc.so.5 (no manual bundle and no system VLC — install VLC via " +
				"your distro's package manager, e.g. 'sudo apt install vlc libvlc-dev')");
		}

		private async Task DownloadAsync(
			LibVLCPackageEntry package,
			string archivePath,
			CancellationToken ct)
		{
			if (File.Exists(archivePath))
			{
				log($"Using cached package: {Path.GetFileName(archivePath)}");

				return;
			}

			log($"Downloading {package.nugetId} {package.version}…");

			using (var handler = new HttpClientHandler())
			using (var http = new HttpClient(handler))
			{
				http.Timeout = TimeSpan.FromMinutes(15);

				using (var response = await http.GetAsync(
					package.PackageUrl,
					HttpCompletionOption.ResponseHeadersRead,
					ct).ConfigureAwait(false))
				{
					response.EnsureSuccessStatusCode();

					using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
					using (var output = new FileStream(archivePath, FileMode.Create, FileAccess.Write, FileShare.None))
					{
						await input.CopyToAsync(output, 1 << 16, ct).ConfigureAwait(false);
					}
				}
			}
		}

		private void Extract(
			LibVLCPackageEntry package,
			string archivePath,
			string ridDir,
			LibVLCBootstrapResult result)
		{
			// nupkg is a zip; native payloads live under runtimes/<rid>/native/.
			string nativePrefix = package.ridPath.Replace('\\', '/').TrimEnd('/') + "/";

			using (ZipArchive archive = ZipFile.OpenRead(archivePath))
			{
				foreach (ZipArchiveEntry item in archive.Entries)
				{
					if (string.IsNullOrEmpty(item.Name)) // directory entries
						continue;

					string normalized = item.FullName.Replace('\\', '/');

					if (!normalized.StartsWith(nativePrefix, StringComparison.OrdinalIgnoreCase))
						continue;

					// Preserve the relative path under native/ (the plugins/ tree
					// keeps its subfolder structure).
					string relative = normalized.Substring(nativePrefix.Length);

					string dest = Path.Combine(ridDir, relative.Replace('/', Path.DirectorySeparatorChar));

					Directory.CreateDirectory(Path.GetDirectoryName(dest) ?? ridDir);

					item.ExtractToFile(dest, overwrite: true);

					result.Installed.Add(relative);
				}
			}
		}
	}
}
