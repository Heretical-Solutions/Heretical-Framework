using System;
using System.Diagnostics;
using System.IO;

namespace HereticalSolutions.Profiling.DotnetTrace
{
	/// <summary>
	/// Launches and manages dotnet-trace as an external process.
	/// Collects CPU/GC event traces from a target .NET process into a trace file.
	/// </summary>
	/// <remarks>
	/// dotnet-trace requires .NET Core 3.0+ / .NET 5+ on the target process (CoreCLR).
	/// It cannot attach to Unity Mono processes. Use this for profiling
	/// non-Unity .NET applications built on this framework.
	/// </remarks>
	public sealed class DotnetTraceLauncher
		: IDisposable
	{
		private Process process;
		private bool isCollecting;

		/// <summary>
		/// Whether a trace collection is currently in progress.
		/// </summary>
		public bool IsCollecting => isCollecting;

		/// <summary>
		/// The output file path of the current or last collection.
		/// </summary>
		public string LastOutputPath { get; private set; }

		/// <summary>
		/// Fired when the collection completes.
		/// </summary>
		public event Action<string> OnCollectionComplete;

		/// <summary>
		/// Fired on error.
		/// </summary>
		public event Action<string> OnError;

		/// <summary>
		/// Checks whether dotnet-trace is installed and available.
		/// </summary>
		public static bool IsInstalled()
		{
			try
			{
				var psi = new ProcessStartInfo
				{
					FileName = "dotnet-trace",
					Arguments = "--version",
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					UseShellExecute = false,
					CreateNoWindow = true,
				};

				using var p = Process.Start(psi);
				p.WaitForExit(5000);
				return p.ExitCode == 0;
			}
			catch
			{
				return false;
			}
		}

		/// <summary>
		/// Starts collecting a trace from the target process.
		/// </summary>
		/// <param name="processId">PID of the target .NET process.</param>
		/// <param name="outputPath">Output trace file path (.nettrace).</param>
		/// <param name="profile">
		/// Collection profile: "cpu-sampling" (default), "gc-verbose", "gc-collect".
		/// </param>
		public void StartCollection(
			int processId,
			string outputPath = null,
			string profile = null)
		{
			if (isCollecting)
				throw new InvalidOperationException(
					"Already collecting. Call StopCollection() first.");

			if (string.IsNullOrEmpty(outputPath))
			{
				outputPath = Path.Combine(
					Path.GetTempPath(),
					$"trace-{DateTime.Now:yyyyMMdd-HHmmss}.nettrace");
			}

			LastOutputPath = outputPath;

			string args = $"collect --process-id {processId} --output \"{outputPath}\"";

			if (!string.IsNullOrEmpty(profile))
				args += $" --profile {profile}";

			var psi = new ProcessStartInfo
			{
				FileName = "dotnet-trace",
				Arguments = args,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				UseShellExecute = false,
				CreateNoWindow = true,
			};

			process = new Process
			{
				StartInfo = psi,
				EnableRaisingEvents = true,
			};

			process.Exited += (sender, e) =>
			{
				isCollecting = false;

				if (process.ExitCode == 0 && File.Exists(outputPath))
					OnCollectionComplete?.Invoke(outputPath);
				else
					OnError?.Invoke($"dotnet-trace exited with code {process.ExitCode}");
			};

			process.Start();
			isCollecting = true;
		}

		/// <summary>
		/// Stops the current trace collection. The trace file is finalized.
		/// </summary>
		public void StopCollection()
		{
			if (!isCollecting || process == null)
				return;

			try
			{
				// dotnet-trace stops on Enter key or Ctrl+C
				// Since we redirect stdin, we need to kill the process
				process.Kill();
				process.WaitForExit(5000);
			}
			catch
			{
				// Process may have already exited
			}
			finally
			{
				isCollecting = false;
			}
		}

		/// <summary>
		/// Converts a .nettrace file to SpeedScope format.
		/// </summary>
		/// <param name="tracePath">Path to the .nettrace file.</param>
		/// <returns>Path to the .speedscope.json file, or null on failure.</returns>
		public static string ConvertToSpeedScope(
			string tracePath)
		{
			if (!File.Exists(tracePath))
				return null;

			string speedscopePath = Path.ChangeExtension(tracePath, ".speedscope.json");

			try
			{
				var psi = new ProcessStartInfo
				{
					FileName = "dotnet-trace",
					Arguments = $"convert --format speedscope \"{tracePath}\"",
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					UseShellExecute = false,
					CreateNoWindow = true,
				};

				using var p = Process.Start(psi);
				p.WaitForExit(30000); // Conversion can take a while for large traces

				if (p.ExitCode == 0 && File.Exists(speedscopePath))
					return speedscopePath;

				return null;
			}
			catch
			{
				return null;
			}
		}

		/// <summary>
		/// Opens a SpeedScope file in the default browser.
		/// </summary>
		public static void OpenInSpeedScope(
			string speedscopePath)
		{
			if (!File.Exists(speedscopePath))
				return;

			// Open speedscope.app with the file URL
			// SpeedScope supports loading via URL hash parameter
			string fileUrl = new Uri(speedscopePath).AbsoluteUri;

			Process.Start(new ProcessStartInfo
			{
				FileName = $"https://www.speedscope.app#profileUrl={fileUrl}",
				UseShellExecute = true,
			});
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			StopCollection();
			process?.Dispose();
			process = null;
		}
	}
}
