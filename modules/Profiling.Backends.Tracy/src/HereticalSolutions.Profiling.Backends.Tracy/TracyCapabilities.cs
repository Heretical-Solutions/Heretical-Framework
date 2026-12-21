using System;
using System.IO;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Profiling.Backends.Tracy
{
	/// <summary>
	/// Describes the profiling capabilities of the environment Tracy is running
	/// in, and explains how to enable the ones that are currently unavailable.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Tracy's sampling, context-switch and system-trace features are compiled
	/// into the native client. Whether they produce data depends on the host
	/// kernel, not on the binary. On Linux the sampler opens a perf event, which
	/// the kernel refuses unless <c>kernel.perf_event_paranoid</c> is low enough
	/// (or the process holds <c>CAP_PERFMON</c>/<c>CAP_SYS_ADMIN</c>).
	/// </para>
	/// <para>
	/// This type reads that setting so the framework can tell you exactly why
	/// deep sampling is or is not working, instead of leaving you with an empty
	/// timeline.
	/// </para>
	/// </remarks>
	public static class TracyCapabilities
	{
		/// <summary>
		/// Whether the sampler can be expected to attach on this host.
		/// </summary>
		public static bool SamplingLikelyWorks => SamplingBlocker == null;

		/// <summary>
		/// A human-readable reason sampling will not attach, or <c>null</c> when
		/// it should work.
		/// </summary>
		public static string SamplingBlocker { get; private set; }

		/// <summary>
		/// The raw <c>kernel.perf_event_paranoid</c> value, or -1 when it could
		/// not be read (non-Linux, or procfs unavailable).
		/// </summary>
		public static int PerfEventParanoid { get; private set; } = -1;

		/// <summary>
		/// The property-name of the platform this probe ran on.
		/// </summary>
		public static string Platform =>
			RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? "Linux"
			: RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "Windows"
			: RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "macOS"
			: "Unknown";

		/// <summary>
		/// A ready-to-log summary including remediation when sampling is blocked.
		/// </summary>
		public static string Describe()
		{
			if (SamplingLikelyWorks)
			{
				return $"[Tracy] Sampling: available ({Platform}).";
			}

			return
				$"[Tracy] Sampling: unavailable ({Platform}). Reason: {SamplingBlocker}";
		}

		static TracyCapabilities()
		{
			Probe();
		}

		/// <summary>
		/// Re-runs the capability probe (e.g. after a sysctl change).
		/// </summary>
		public static void Refresh()
		{
			Probe();
		}

		private static void Probe()
		{
			SamplingBlocker = null;
			PerfEventParanoid = -1;

			if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
			{
				// ETW is used instead of perf events. It generally works for a
				// normal user; failures are reported by the client itself.
				return;
			}

			if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
			{
				return;
			}

			if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
			{
				SamplingBlocker = "unsupported platform for perf-based sampling.";
				return;
			}

			string raw = ReadProcFile("/proc/sys/kernel/perf_event_paranoid");

			if (raw == null || !int.TryParse(raw.Trim(), out int paranoid))
			{
				// Cannot read the setting (container, restricted procfs). Do not
				// claim it is broken; the client will report its own failure.
				SamplingBlocker =
					"could not read /proc/sys/kernel/perf_event_paranoid. " +
					"If sampling shows no data, lower it to 1 (see the module README).";
				return;
			}

			PerfEventParanoid = paranoid;

			if (paranoid >= 2)
			{
				SamplingBlocker =
					$"kernel.perf_event_paranoid={paranoid} blocks unprivileged perf_event_open. " +
					"Run: sudo sysctl -w kernel.perf_event_paranoid=1  " +
					"(or grant the process CAP_PERFMON / CAP_SYS_ADMIN).";
			}
		}

		private static string ReadProcFile(
			string path)
		{
			try
			{
				if (File.Exists(path))
					return File.ReadAllText(path);
			}
			catch
			{
				// procfs may be masked; treat as unknown.
			}

			return null;
		}
	}
}

