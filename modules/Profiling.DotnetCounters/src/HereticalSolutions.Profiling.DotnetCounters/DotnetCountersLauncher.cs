using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace HereticalSolutions.Profiling.DotnetCounters
{
	/// <summary>
	/// Launches and manages dotnet-counters as an external process.
	/// Monitors real-time performance counters of a target .NET process.
	/// </summary>
	/// <remarks>
	/// dotnet-counters requires .NET 5+ on the target process (CoreCLR).
	/// It cannot attach to Unity Mono processes. Use this for profiling
	/// non-Unity .NET applications built on this framework.
	/// </remarks>
	public sealed class DotnetCountersLauncher
		: IDisposable
	{
		private Process process;
		private readonly StringBuilder outputBuffer;
		private bool isRunning;

		/// <summary>
		/// Whether the dotnet-counters process is currently running.
		/// </summary>
		public bool IsRunning => isRunning;

		/// <summary>
		/// The process ID being monitored, or -1 when not running.
		/// </summary>
		public int TargetProcessId { get; private set; }

		/// <summary>
		/// Fired when a line of counter output is received.
		/// </summary>
		public event Action<string> OnOutput;

		/// <summary>
		/// Fired when the process exits.
		/// </summary>
		public event Action<int> OnExit;

		/// <summary>
		/// Initializes a new launcher.
		/// </summary>
		public DotnetCountersLauncher()
		{
			outputBuffer = new StringBuilder();
			TargetProcessId = -1;
		}

		/// <summary>
		/// Checks whether dotnet-counters is installed and available.
		/// </summary>
		/// <returns>True if dotnet-counters is found on PATH.</returns>
		public static bool IsInstalled()
		{
			try
			{
				var psi = new ProcessStartInfo
				{
					FileName = "dotnet-counters",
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
		/// Lists running .NET processes that dotnet-counters can attach to.
		/// </summary>
		/// <returns>Array of "PID ProcessName" strings.</returns>
		public static string[] ListProcesses()
		{
			try
			{
				var psi = new ProcessStartInfo
				{
					FileName = "dotnet-counters",
					Arguments = "ps",
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					UseShellExecute = false,
					CreateNoWindow = true,
				};

				using var p = Process.Start(psi);
				string output = p.StandardOutput.ReadToEnd();
				p.WaitForExit(5000);

				if (p.ExitCode != 0)
					return Array.Empty<string>();

				var lines = output.Split(
					new[] { '\r', '\n' },
					StringSplitOptions.RemoveEmptyEntries);

				// Skip header lines
				var result = new List<string>();
				foreach (var line in lines)
				{
					string trimmed = line.Trim();
					if (trimmed.Length > 0 && !trimmed.StartsWith("PID"))
						result.Add(trimmed);
				}

				return result.ToArray();
			}
			catch
			{
				return Array.Empty<string>();
			}
		}

		/// <summary>
		/// Starts monitoring a target process.
		/// </summary>
		/// <param name="processId">PID of the target .NET process.</param>
		/// <param name="refreshIntervalSeconds">Counter refresh interval in seconds.</param>
		public void StartMonitoring(
			int processId,
			int refreshIntervalSeconds = 1)
		{
			if (isRunning)
				throw new InvalidOperationException(
					"Already monitoring. Call Stop() first.");

			TargetProcessId = processId;

			var psi = new ProcessStartInfo
			{
				FileName = "dotnet-counters",
				Arguments = $"monitor --process-id {processId} --refresh-interval {refreshIntervalSeconds}",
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

			process.OutputDataReceived += (sender, e) =>
			{
				if (e.Data != null)
					OnOutput?.Invoke(e.Data);
			};

			process.ErrorDataReceived += (sender, e) =>
			{
				if (e.Data != null)
					OnOutput?.Invoke($"[stderr] {e.Data}");
			};

			process.Exited += (sender, e) =>
			{
				isRunning = false;
				OnExit?.Invoke(process.ExitCode);
			};

			process.Start();
			process.BeginOutputReadLine();
			process.BeginErrorReadLine();

			isRunning = true;
		}

		/// <summary>
		/// Stops monitoring.
		/// </summary>
		public void Stop()
		{
			if (!isRunning || process == null)
				return;

			try
			{
				process.Kill();
				process.WaitForExit(3000);
			}
			catch
			{
				// Process may have already exited
			}
			finally
			{
				isRunning = false;
				TargetProcessId = -1;
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			Stop();
			process?.Dispose();
			process = null;
		}
	}
}
