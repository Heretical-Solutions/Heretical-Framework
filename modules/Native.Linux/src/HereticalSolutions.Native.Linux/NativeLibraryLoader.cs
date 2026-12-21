using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Native.Linux
{
	public static class NativeLibraryLoader
	{
		// P/Invoke declarations for loading libraries dynamically
		[DllImport("libdl.so", SetLastError = true)]
		private static extern IntPtr dlopen(
			string filename,
			int flags);

		[DllImport("libdl.so", SetLastError = true)]
		private static extern IntPtr dlerror();

		private const int RTLD_NOW = 2;

		public static event Action<string>
			OnFailedToRetrieveCurrentArchitecture;

		public static event Action<string>
			OnSOFound;

		public static event Action<string, string>
			OnSOWithMatchingArchitectureFound;

		public static event Action<string, string>
			OnSOArchitectureFound;

		public static event Action<string, string>
			OnLoadInitiated;

		public static event Action<string>
			OnLibraryLoaded;

		public static event Action<string, string>
			OnLibraryLoadFailed;

		// 2. Get the current architecture (x86_64, arm64, etc.)
		private static string GetCurrentArchitecture()
		{
			string architecture = string.Empty;

			try
			{
				// Use `uname -m` to get architecture directly (x86_64, arm64, etc.)
				var process = new Process();

				process
					.StartInfo
					.FileName = "uname";

				process
					.StartInfo
					.Arguments = "-m";

				process
					.StartInfo
					.RedirectStandardOutput = true;

				process
					.StartInfo
					.UseShellExecute = false;

				process.Start();

				architecture = process
					.StandardOutput
					.ReadToEnd()
					.Trim();

				process.WaitForExit();
			}
			catch (Exception e)
			{
				OnFailedToRetrieveCurrentArchitecture?.Invoke(
					e.Message);
			}

			return architecture;
		}

		// 3. Scan for .so files in a given folder (filters by architecture)
		private static List<string> ScanForSOFiles(
			string folderPath,
			string architecture)
		{
			List<string> soFiles = new List<string>();

			string[] files = Directory.GetFiles(
				folderPath,
				"*.so",
				SearchOption.AllDirectories); // Recursive search

			foreach (string file in files)
			{
				OnSOFound?.Invoke(file);

				// Fuck it, we ball
				// if (IsFileForArchitecture(file, architecture))
				if (true)
				{
					OnSOWithMatchingArchitectureFound?.Invoke(
						file,
						architecture);

					soFiles.Add(file);
				}
			}

			return soFiles;
		}

		// Extract the architecture info from the .so file using the `file` command
		private static string GetArchitectureFromFile(
			string file)
		{
			var process = new Process();

			process
				.StartInfo
				.FileName = "file";

			process
				.StartInfo
				.Arguments = file;

			process
				.StartInfo
				.RedirectStandardOutput = true;

			process
				.StartInfo
				.UseShellExecute = false;  // Necessary for redirection

			process.Start();

			string output = process
				.StandardOutput
				.ReadToEnd();

			process.WaitForExit();

			// Example output: "libyourlib.so: ELF 64-bit LSB shared object, x86-64"
			if (output.Contains("x86_64"))
			{
				return "x86_64";
			}
			else if (output.Contains("arm64")
				|| output.Contains("aarch64"))
			{
				return "arm64";
			}

			// Add more as necessary
			return "unknown";
		}

		// 4. Get dependencies of a .so file using ldd
		private static List<string> GetDependencies(
			string soFile)
		{
			List<string> dependencies = new List<string>();

			var process = new Process();

			process
				.StartInfo
				.FileName = "ldd";

			process
				.StartInfo
				.Arguments = soFile;

			process
				.StartInfo
				.RedirectStandardOutput = true;

			process
				.StartInfo
				.UseShellExecute = false;  // Necessary for redirection

			process.Start();

			string output = process
				.StandardOutput
				.ReadToEnd();

			process.WaitForExit();

			string[] lines = output.Split('\n');

			foreach (var line in lines)
			{
				if (line.Contains("=>"))
				{
					string dep = line.Split(
						new string[] { "=>" },
						StringSplitOptions.None)[0].Trim();

					dependencies.Add(dep);
				}
			}

			return dependencies;
		}

		// 5. Sort libraries based on their dependencies
		private static List<string> SortByDependencies(
			List<string> soFiles,
			Dictionary<string, List<string>> dependencies)
		{
			List<string> sortedFiles = new List<string>();

			// Perform a basic sorting based on dependencies (topological sort is ideal)
			while (soFiles.Count > 0)
			{
				foreach (var file in soFiles)
				{
					if (AllDependenciesLoaded(
						file,
						sortedFiles,
						dependencies))
					{
						sortedFiles.Add(file);

						soFiles.Remove(file);

						break;
					}
				}
			}

			return sortedFiles;
		}

		// Helper to check if all dependencies of a library are already loaded
		private static bool AllDependenciesLoaded(
			string file,
			List<string> loadedFiles,
			Dictionary<string, List<string>> dependencies)
		{
			foreach (var dep in dependencies[file])
			{
				if (!loadedFiles.Contains(dep))
				{
					return false;
				}
			}

			return true;
		}

		// 6. Load libraries with dlopen and report errors with dlerror
		public static void LoadLibraries(
			string folderPath)
		{
			string currentArchitecture = GetCurrentArchitecture();

			OnLoadInitiated?.Invoke(
				folderPath,
				currentArchitecture);

			// Step 1: Scan for .so files
			List<string> soFiles = ScanForSOFiles(
				folderPath,
				currentArchitecture);

			// Step 2: Get dependencies for each .so file
			Dictionary<string, List<string>> dependencies =
				new Dictionary<string, List<string>>();

			foreach (var soFile in soFiles)
			{
				dependencies[soFile] = GetDependencies(
					soFile);
			}

			// Step 3: Sort the .so files by dependencies
			List<string> sortedFiles = SortByDependencies(
				soFiles,
				dependencies);

			// Step 4: Load the sorted libraries
			foreach (string file in sortedFiles)
			{
				IntPtr handle = dlopen(
					file,
					RTLD_NOW);

				if (handle == IntPtr.Zero)
				{
					IntPtr errorPtr = dlerror();

					string errorMessage = Marshal.PtrToStringAnsi(errorPtr);

					OnLibraryLoadFailed?.Invoke(
						file,
						errorMessage);
				}
				else
				{
					OnLibraryLoaded?.Invoke(
						file);
				}
			}

			OnFailedToRetrieveCurrentArchitecture = null;

			OnSOFound = null;

			OnSOWithMatchingArchitectureFound = null;

			OnSOArchitectureFound = null;

			OnLoadInitiated = null;

			OnLibraryLoaded = null;

			OnLibraryLoadFailed = null;
		}
	}
}
