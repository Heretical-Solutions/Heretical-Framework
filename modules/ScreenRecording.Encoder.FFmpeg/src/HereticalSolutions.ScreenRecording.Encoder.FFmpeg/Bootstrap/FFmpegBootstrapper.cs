using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg
{
	/// <summary>
	/// Result of a bootstrapper install/verify pass.
	/// </summary>
	public sealed class FFmpegBootstrapResult
	{
		public string Rid;
		public bool Success;
		public readonly List<string> Installed = new List<string>();
		public readonly List<string> Missing = new List<string>();
		public readonly List<string> Corrupt = new List<string>();
		public string Error;

		public override string ToString()
		{
			var sb = new StringBuilder();
			sb.Append($"[{Rid}] success={Success}");
			if (Installed.Count > 0) sb.Append($", installed {Installed.Count}");
			if (Missing.Count > 0) sb.Append($", missing {Missing.Count}");
			if (Corrupt.Count > 0) sb.Append($", corrupt {Corrupt.Count}");
			if (!string.IsNullOrEmpty(Error)) sb.Append($", error: {Error}");
			return sb.ToString();
		}
	}

	/// <summary>
	/// Downloads, verifies (SHA-256), extracts and installs the pinned FFmpeg
	/// shared-library bundle for a platform into a plain folder, per
	/// <c>ffmpeg-manifest.json</c>. No NuGet, nothing resolved from the OS.
	///
	/// This core is deliberately free of any Unity API so it is unit-testable and
	/// reusable; the Unity Editor layer (<c>ScreenRecording.Editor</c>) only
	/// supplies paths and a menu entry point.
	/// </summary>
	public sealed class FFmpegBootstrapper
	{
		private readonly string pluginsFFmpegRoot;
		private readonly Action<string> log;

		public FFmpegBootstrapper(string pluginsFFmpegRoot, Action<string> log = null)
		{
			if (string.IsNullOrEmpty(pluginsFFmpegRoot))
			{
				throw new ArgumentException("Plugins FFmpeg root path is required", nameof(pluginsFFmpegRoot));
			}

			this.pluginsFFmpegRoot = pluginsFFmpegRoot;
			this.log = log ?? (_ => { });
		}

		/// <summary>
		/// Verifies that every manifest-listed file for the rid exists and matches
		/// its pinned SHA-256. Does not download anything.
		/// </summary>
		public FFmpegBootstrapResult VerifyInstalled(FFmpegManifest manifest, string rid)
		{
			var result = new FFmpegBootstrapResult { Rid = rid };

			if (!manifest.TryGetRid(rid, out FFmpegRidEntry entry) || !entry.IsInstallable)
			{
				result.Error = $"No installable manifest entry for rid '{rid}'.";
				return result;
			}

			string ridDir = GetRidDir(entry);

			foreach (FFmpegFileEntry file in entry.files)
			{
				string full = Path.Combine(ridDir, file.path);

				if (!File.Exists(full))
				{
					result.Missing.Add(file.path);
					continue;
				}

				string hash = ComputeSha256(full);
				if (!string.Equals(hash, file.sha256, StringComparison.OrdinalIgnoreCase))
				{
					result.Corrupt.Add(file.path);
				}
			}

			result.Success = result.Missing.Count == 0 && result.Corrupt.Count == 0;
			return result;
		}

		/// <summary>
		/// Downloads the pinned archive, verifies the archive hash, extracts the
		/// manifest-listed files, verifies each file hash, and (on Linux) recreates
		/// the soname symlink chain. Idempotent: re-run repairs/reinstalls.
		/// </summary>
		public async Task<FFmpegBootstrapResult> InstallAsync(
			FFmpegManifest manifest,
			string rid,
			CancellationToken ct = default)
		{
			var result = new FFmpegBootstrapResult { Rid = rid };

			if (!manifest.TryGetRid(rid, out FFmpegRidEntry entry) || !entry.IsInstallable)
			{
				result.Error = $"No installable manifest entry for rid '{rid}'.";
				return result;
			}

			string ridDir = GetRidDir(entry);
			Directory.CreateDirectory(ridDir);

			string archivePath = Path.Combine(
				Path.GetTempPath(),
				$"ffmpeg_{rid}_{entry.source.archiveSha256.Substring(0, 12)}.{ArchiveExtension(entry)}");

			try
			{
				// 1. Download (skip if a matching cached archive exists).
				await EnsureArchiveAsync(entry, archivePath, ct).ConfigureAwait(false);

				// 2. Verify archive hash.
				log("Verifying archive checksum…");
				string archiveHash = ComputeSha256(archivePath);
				if (!string.Equals(archiveHash, entry.source.archiveSha256, StringComparison.OrdinalIgnoreCase))
				{
					result.Error =
						$"Archive checksum mismatch.\n expected {entry.source.archiveSha256}\n actual   {archiveHash}";
					return result;
				}

				// 3. Extract the manifest-listed files.
				log("Extracting…");
				Extract(entry, archivePath, ridDir, result);

				// 4. Recreate soname symlinks (Linux/macOS).
				if (rid.StartsWith("linux", StringComparison.Ordinal) ||
					rid.StartsWith("osx", StringComparison.Ordinal))
				{
					CreateSonameSymlinks(ridDir, entry, log);
				}

				// 5. Verify installed files.
				FFmpegBootstrapResult verify = VerifyInstalled(manifest, rid);
				result.Installed.AddRange(result.Installed.Count > 0 ? result.Installed : GetPaths(entry));
				result.Missing.AddRange(verify.Missing);
				result.Corrupt.AddRange(verify.Corrupt);
				result.Success = verify.Success;

				log(result.Success
					? $"FFmpeg for {rid} installed and verified."
					: $"FFmpeg for {rid} installed but verification reported problems.");
			}
			catch (OperationCanceledException)
			{
				result.Error = "Cancelled.";
				throw;
			}
			catch (Exception ex)
			{
				result.Error = ex.Message;
				result.Success = false;
			}

			return result;
		}

		private async Task EnsureArchiveAsync(
			FFmpegRidEntry entry,
			string archivePath,
			CancellationToken ct)
		{
			if (File.Exists(archivePath) &&
				string.Equals(ComputeSha256(archivePath), entry.source.archiveSha256, StringComparison.OrdinalIgnoreCase))
			{
				log("Using cached archive (checksum already matches).");
				return;
			}

			log($"Downloading {entry.source.bundle ?? entry.source.url}…");

			using (var handler = new HttpClientHandler())
			using (var http = new HttpClient(handler))
			{
				http.Timeout = TimeSpan.FromMinutes(15);

				using (var response = await http.GetAsync(entry.source.url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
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
			FFmpegRidEntry entry,
			string archivePath,
			string ridDir,
			FFmpegBootstrapResult result)
		{
			string type = (entry.source.archiveType ?? "zip").ToLowerInvariant();

			if (type == "zip")
			{
				ExtractZip(entry, archivePath, ridDir);
			}
			else
			{
				throw new NotSupportedException(
					$"Archive type '{entry.source.archiveType}' is not supported by the managed " +
					"extractor. Use .zip bundles, or extend FFmpegBootstrapper for tar.xz.");
			}
		}

		private void ExtractZip(FFmpegRidEntry entry, string archivePath, string ridDir)
		{
			// Only extract the files the manifest tracks (by base name), so the
			// installed set is exactly the verified set. BtbN zip layout:
			// <bundle>/{bin,lib,include}/... — the FFmpeg DLLs live under bin/.
			var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (FFmpegFileEntry file in entry.files)
			{
				wanted.Add(Path.GetFileName(file.path));
			}

			using (ZipArchive archive = ZipFile.OpenRead(archivePath))
			{
				foreach (ZipArchiveEntry item in archive.Entries)
				{
					if (string.IsNullOrEmpty(item.Name)) // directory entries
					{
						continue;
					}

					if (!wanted.Contains(item.Name))
					{
						continue;
					}

					string dest = Path.Combine(ridDir, item.Name);
					Directory.CreateDirectory(Path.GetDirectoryName(dest) ?? ridDir);
					item.ExtractToFile(dest, overwrite: true);
				}
			}
		}

		private static void CreateSonameSymlinks(
			string ridDir,
			FFmpegRidEntry entry,
			Action<string> log)
		{
			// For "lib/libavcodec.so.62.28.102" create:
			//   libavcodec.so.62 -> libavcodec.so.62.28.102
			//   libavcodec.so    -> libavcodec.so.62
			foreach (FFmpegFileEntry file in entry.files)
			{
				string fileName = Path.GetFileName(file.path);
				string dir = Path.GetDirectoryName(file.path);
				string targetDir = string.IsNullOrEmpty(dir) ? ridDir : Path.Combine(ridDir, dir);

				if (!fileName.Contains(".so."))
				{
					continue;
				}

				int soIndex = fileName.IndexOf(".so.", StringComparison.Ordinal);
				string baseName = fileName.Substring(0, soIndex);              // libavcodec
				string afterSo = fileName.Substring(soIndex + 4);              // 62.28.102
				int dot = afterSo.IndexOf('.');
				string majorPart = dot > 0 ? afterSo.Substring(0, dot) : afterSo; // 62

				string soname = $"{baseName}.so.{majorPart}";                   // libavcodec.so.62
				string linkerName = $"{baseName}.so";                           // libavcodec.so

				TryCreateLink(targetDir, fileName, soname, log);
				TryCreateLink(targetDir, soname, linkerName, log);
			}
		}

		private static void TryCreateLink(string dir, string target, string linkName, Action<string> log)
		{
			string linkPath = Path.Combine(dir, linkName);

			try
			{
				Directory.CreateDirectory(dir);

				if (File.Exists(linkPath))
				{
					File.Delete(linkPath);
				}

				// File.CreateSymbolicLink is .NET 6+ and unavailable on Unity's
				// Mono / .NET Standard 2.1 runtime, so shell out to `ln -s`. This
				// path only ever runs in the Editor (Linux/macOS), never on-device.
				CreateSymlinkViaShell(target, linkPath);
			}
			catch (Exception ex)
			{
				log($"  (symlink {linkName} skipped: {ex.Message})");
			}
		}

		private static void CreateSymlinkViaShell(string target, string linkPath)
		{
			var startInfo = new System.Diagnostics.ProcessStartInfo
			{
				FileName = "/bin/ln",
				Arguments = "-sf \"" + target.Replace("\"", "\\\"") + "\" \"" + linkPath.Replace("\"", "\\\"") + "\"",
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardError = true,
			};

			using (var process = System.Diagnostics.Process.Start(startInfo))
			{
				process.WaitForExit(10000);

				if (process.ExitCode != 0)
				{
					string err = process.StandardError.ReadToEnd();
					throw new IOException($"ln -sf failed (exit {process.ExitCode}): {err}");
				}
			}
		}

		private string GetRidDir(FFmpegRidEntry entry)
		{
			string dest = string.IsNullOrEmpty(entry.destDir) ? "" : entry.destDir;
			return Path.Combine(pluginsFFmpegRoot, dest);
		}

		private static List<string> GetPaths(FFmpegRidEntry entry)
		{
			var list = new List<string>();
			foreach (FFmpegFileEntry f in entry.files)
			{
				list.Add(f.path);
			}
			return list;
		}

		private static string ArchiveExtension(FFmpegRidEntry entry)
		{
			return (entry.source.archiveType ?? "zip").Replace(".", "");
		}

		private static string ComputeSha256(string path)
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
