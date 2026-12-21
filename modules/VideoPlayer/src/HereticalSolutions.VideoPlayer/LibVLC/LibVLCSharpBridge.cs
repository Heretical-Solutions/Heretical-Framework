using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

using LibVLCSharp.Shared;

namespace HereticalSolutions.VideoPlayer.LibVLC
{
	/// <summary>
	/// One-time LibVLC core initialization and native library path probing.
	///
	/// Engine-free by design: the caller supplies candidate search directories
	/// (the Unity layer passes Application.dataPath-based plugin folders; a
	/// non-Unity host passes its own). On Windows/macOS the resolved directory
	/// is handed to <c>Core.Initialize(path)</c>; on Linux the loader resolves
	/// bundled libraries through RPATH/system paths — no runtime
	/// LD_LIBRARY_PATH mutation (the legacy backend's setenv trick is
	/// deliberately not ported; the editor-time bootstrapper places the .so
	/// files instead).
	/// </summary>
	public static class LibVLCSharpBridge
	{
		private static bool initialized;

		private static string initializedFrom;

		private static readonly object initLock = new object();

		/// <summary>True once LibVLC core has been initialized in this process.</summary>
		public static bool IsInitialized
		{
			get
			{
				lock (initLock)
				{
					return initialized;
				}
			}
		}

		/// <summary>The directory LibVLC was initialized from, or null for system resolution.</summary>
		public static string InitializedFrom
		{
			get
			{
				lock (initLock)
				{
					return initializedFrom;
				}
			}
		}

		/// <summary>
		/// Initializes LibVLC core exactly once. Probes the supplied candidate
		/// directories for the platform's native libraries; falls back to
		/// system resolution when none match.
		/// </summary>
		/// <param name="candidateLibraryDirs">Directories that may contain libvlc
		/// binaries (probe order). May be null/empty.</param>
		/// <returns>True on success.</returns>
		public static bool EnsureInitialized(IEnumerable<string> candidateLibraryDirs = null)
		{
			lock (initLock)
			{
				if (initialized)
					return true;

				string resolved = FindLibraryDirectory(candidateLibraryDirs);

				if (!string.IsNullOrEmpty(resolved) && !IsLinux())
				{
					// Windows/macOS honor an explicit directory.
					Core.Initialize(resolved);

					initializedFrom = resolved;
				}
				else
				{
					// Linux (and fallback): system/RPATH resolution.
					Core.Initialize();

					initializedFrom = null;
				}

				initialized = true;

				return true;
			}
		}

		/// <summary>
		/// Probes candidate directories plus conventional locations for the
		/// platform's libvlc binaries. Returns null when none match.
		/// </summary>
		public static string FindLibraryDirectory(IEnumerable<string> candidateLibraryDirs)
		{
			foreach (var dir in EnumerateCandidates(candidateLibraryDirs))
			{
				if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
					continue;

				if (HasLibVLCLibrary(dir))
					return dir;
			}

			return null;
		}

		private static IEnumerable<string> EnumerateCandidates(IEnumerable<string> candidateLibraryDirs)
		{
			if (candidateLibraryDirs != null)
			{
				foreach (var dir in candidateLibraryDirs)
					yield return dir;
			}

			string baseDir = AppDomain.CurrentDomain.BaseDirectory;

			string cwd = Environment.CurrentDirectory;

			// Conventional bundled locations relative to the host app.
			yield return Path.Combine(baseDir, "Plugins", "libvlc", RidFolderName());

			yield return Path.Combine(baseDir, "Plugins", "libvlc");

			yield return Path.Combine(baseDir, "libvlc");

			yield return Path.Combine(cwd, "Plugins", "libvlc", RidFolderName());

			yield return Path.Combine(cwd, "libvlc");

			// System locations (Linux/macOS).
			yield return "/usr/lib";

			yield return "/usr/lib/x86_64-linux-gnu";

			yield return "/usr/local/lib";

			yield return "/Applications/VLC.app/Contents/MacOS/lib";
		}

		private static bool HasLibVLCLibrary(string path)
		{
			string[] libraryNames =
			{
				"libvlc.dll", "libvlccore.dll",     // Windows
				"libvlc.so", "libvlccore.so",       // Linux
				"libvlc.5.so", "libvlccore.5.so",   // Linux versioned
				"libvlc.dylib", "libvlccore.dylib", // macOS
			};

			foreach (var name in libraryNames)
			{
				if (File.Exists(Path.Combine(path, name)))
					return true;
			}

			return false;
		}

		private static string RidFolderName()
		{
			if (IsLinux())
				return "linux-x64";

			if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
				return RuntimeInformation.OSArchitecture == Architecture.Arm64
					? "osx-arm64"
					: "osx-x64";

			return "win-x64";
		}

		private static bool IsLinux()
		{
			return RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
		}
	}
}
