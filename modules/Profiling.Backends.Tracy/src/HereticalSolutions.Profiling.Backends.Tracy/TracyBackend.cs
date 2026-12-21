using System;
using System.Collections.Generic;
using System.Threading;

namespace HereticalSolutions.Profiling.Backends.Tracy
{
	/// <summary>
	/// Tracy profiler backend. Pushes/pops zones to Tracy via P/Invoke into
	/// the TracyClient native library. Falls back gracefully when the native
	/// library is not loaded.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Requires the Tracy native library (<c>TracyClient.dll</c> /
	/// <c>TracyClient.so</c>) to be deployed next to the application or on
	/// the loader search path. When it is absent, <see cref="IsAvailable"/>
	/// is <c>false</c> and every surface is a safe no-op.
	/// </para>
	/// <para>
	/// Tracy zones are stack-based per thread. This backend maintains a
	/// per-thread stack of zone contexts to ensure correct LIFO push/pop order.
	/// </para>
	/// </remarks>
	public sealed class TracyBackend
		: IProfilerBackend
	{
		/// <summary>
		/// Tracy zone colors (subset of Tracy's color palette).
		/// </summary>
		public static class Colors
		{
			public const uint Default = 0;
			public const uint Green = 0x00FF00;
			public const uint Red = 0xFF0000;
			public const uint Blue = 0x0000FF;
			public const uint Yellow = 0xFFFF00;
			public const uint Cyan = 0x00FFFF;
			public const uint Magenta = 0xFF00FF;
			public const uint Orange = 0xFFA500;
			public const uint Purple = 0x800080;
		}

		// Per-thread zone stacks for correct LIFO nesting
		private readonly ThreadLocal<Stack<TracyNative.ZoneContext>> zoneStacks =
			new ThreadLocal<Stack<TracyNative.ZoneContext>>(
				() => new Stack<TracyNative.ZoneContext>());

		// Tracks which threads have already been registered with Tracy. Tracy
		// must be told a thread's name from that thread before its first zone.
		private readonly ThreadLocal<bool> threadInitialized =
			new ThreadLocal<bool>(() => false);

		// Plot names emitted to Tracy. Plots are registered lazily on the
		// first frame so that the profiler sees their configuration.
		private const string PlotFrameTimeMs = "Frame Time (ms)";
		private const string PlotFps = "FPS";
		private const string PlotTotalAllocated = "Memory/Total Allocated";
		private const string PlotManagedHeap = "Memory/Managed Heap";
		private const string PlotGcGen0 = "GC/Gen0 Collections";
		private const string PlotGcGen1 = "GC/Gen1 Collections";
		private const string PlotGcGen2 = "GC/Gen2 Collections";
		private const string PlotThreadCount = "Runtime/Threads";
		private const string PlotMarkerCount = "Markers/Call Count";

		private bool plotsRegistered;
		private bool lastConnected;

		/// <summary>
		/// Cached connection state, sampled once per frame in
		/// <see cref="OnFrameEnd"/>. Zone emission consults this flag rather
		/// than calling into native per zone, and skips all native work while
		/// no profiler GUI is attached. This keeps the profiler effectively
		/// free when nobody is watching.
		/// </summary>
		private volatile bool isConnected;

		/// <inheritdoc/>
		public string BackendName => "Tracy";

		/// <inheritdoc/>
		public bool IsAvailable => TracyNative.IsAvailable;

		/// <summary>
		/// Human-readable reason why Tracy is unavailable, or <c>null</c> when available.
		/// </summary>
		public string UnavailableReason => TracyNative.UnavailableReason;

		/// <summary>
		/// Initializes the Tracy main thread. Call once at application startup.
		/// Safe to call multiple times.
		/// </summary>
		public static void InitializeThread(
			string threadName = "Main Thread")
		{
			TracyNative.InitThread(threadName);
		}

		/// <summary>
		/// Whether a Tracy profiler GUI is currently connected.
		/// </summary>
		public static bool IsConnected()
		{
			return TracyNative.IsConnected();
		}

		/// <inheritdoc/>
		public void OnMarkerBegin(
			IProfilingMarker marker)
		{
			if (!TracyNative.IsAvailable)
			{
				zoneStacks.Value.Push(default);
				return;
			}

			// Nothing to record while no profiler is attached. Push a default
			// (invalid) context so the matching OnMarkerEnd stays balanced and
			// never pops a live zone emitted by an earlier frame. An unbalanced
			// pop would end the wrong Tracy zone and can crash the client.
			if (!isConnected)
			{
				zoneStacks.Value.Push(default);
				return;
			}

			// Register this thread with Tracy before its first zone.
			if (!threadInitialized.Value)
			{
				threadInitialized.Value = true;

				TracyNative.InitThread(
					ResolveThreadName());
			}

			uint color = CategoryToColor(marker.Category);

			var ctx = TracyNative.BeginZone(marker.Name, color);

			zoneStacks.Value.Push(ctx);
		}

		/// <inheritdoc/>
		public void OnMarkerEnd(
			IProfilingMarker marker,
			double elapsedMs,
			long allocatedBytes)
		{
			if (!TracyNative.IsAvailable)
				return;

			var stack = zoneStacks.Value;

			if (stack.Count == 0)
				return; // Unbalanced — skip

			var ctx = stack.Pop();

			// Surface per-scope data as a zone value: the metric Tracy shows
			// inline in the zone tooltip/statistics. GC allocation is the most
			// useful cross-marker metric, so use it when present, otherwise
			// fall back to the elapsed time in microseconds.
			TracyNative.ZoneValue(
				ctx,
				allocatedBytes > 0
					? (ulong)allocatedBytes
					: (ulong)Math.Max(0, elapsedMs * 1000.0));

			TracyNative.EndZone(ctx);
		}

		/// <inheritdoc/>
		public void OnFrameEnd(
			IProfilerSession session)
		{
			if (!TracyNative.IsAvailable)
				return;

			RegisterPlotsOnce();

			// Frame heartbeat
			TracyNative.FrameMark();

			// Frame-time and FPS plots from the session's frame history.
			var history = session?.FrameHistory;

			if (history != null && history.Count > 0)
			{
				var frame = history.GetFrame(history.Count - 1);

				double frameTimeMs = frame.FrameTimeMs;

				TracyNative.Plot(PlotFrameTimeMs, frameTimeMs);

				if (frameTimeMs > 0)
					TracyNative.Plot(PlotFps, 1000.0 / frameTimeMs);
			}

			// GC heap plots. The GC counters are cheap enough to poll once
			// per frame and give Tracy a meaningful memory graph. The source
			// backend's Unity-only "Total Reserved" and "Mono Heap" plots have
			// no engine-independent equivalent and are not emitted here.
			TracyNative.Plot(
				PlotTotalAllocated,
				GC.GetTotalAllocatedBytes(false));

			TracyNative.Plot(
				PlotManagedHeap,
				GC.GetTotalMemory(false));

			// GC and thread-count counters. These are cheap and give the
			// timeline useful context (GC spikes, thread churn).
			TracyNative.Plot(PlotGcGen0, GC.CollectionCount(0));
			TracyNative.Plot(PlotGcGen1, GC.CollectionCount(1));
			TracyNative.Plot(PlotGcGen2, GC.CollectionCount(2));

			TracyNative.Plot(
				PlotThreadCount,
				GetThreadCount());

			NotifyConnectionChange();
		}

		private static long GetThreadCount()
		{
			try
			{
				return System.Diagnostics.Process
					.GetCurrentProcess()
					.Threads
					.Count;
			}
			catch
			{
				return 0;
			}
		}

		/// <summary>
		/// Registers Tracy plots once. Tracy requires <c>plot_config</c> to be
		/// emitted before the first value so the plot appears with the right
		/// format and color.
		/// </summary>
		private void RegisterPlotsOnce()
		{
			if (plotsRegistered)
				return;

			plotsRegistered = true;

			TracyNative.PlotConfig(
				PlotFrameTimeMs,
				TracyNative.TracyPlotFormat.Number,
				fill: true,
				color: 0xFF8000);

			TracyNative.PlotConfig(
				PlotFps,
				TracyNative.TracyPlotFormat.Number,
				fill: false,
				color: 0x00FF00);

			TracyNative.PlotConfig(
				PlotTotalAllocated,
				TracyNative.TracyPlotFormat.Memory,
				fill: true,
				color: 0x4080FF);

			TracyNative.PlotConfig(
				PlotManagedHeap,
				TracyNative.TracyPlotFormat.Memory,
				fill: false,
				color: 0xFF4040);

			TracyNative.PlotConfig(
				PlotGcGen0,
				TracyNative.TracyPlotFormat.Number,
				step: true,
				fill: false,
				color: 0xC0C0FF);

			TracyNative.PlotConfig(
				PlotGcGen1,
				TracyNative.TracyPlotFormat.Number,
				step: true,
				fill: false,
				color: 0xA0A0FF);

			TracyNative.PlotConfig(
				PlotGcGen2,
				TracyNative.TracyPlotFormat.Number,
				step: true,
				fill: false,
				color: 0x8080FF);

			TracyNative.PlotConfig(
				PlotThreadCount,
				TracyNative.TracyPlotFormat.Number,
				fill: false,
				color: 0xC0FFC0);

			TracyNative.AppInfo("Heretical Solutions Profiling — Tracy backend");
		}

		/// <summary>
		/// Emits a message the first time the profiler GUI connects (and when
		/// it disconnects), so the Tracy message log shows session boundaries.
		/// </summary>
		private void NotifyConnectionChange()
		{
			bool connected = TracyNative.IsConnected();

			// Publish the state for the cheap per-zone guard.
			isConnected = connected;

			if (connected == lastConnected)
				return;

			lastConnected = connected;

			TracyNative.EmitMessage(
				connected
					? "Tracy profiler connected."
					: "Tracy profiler disconnected.",
				connected ? Colors.Green : Colors.Red);
		}

		/// <summary>
		/// Returns a display name for the calling thread. The first thread
		/// gets a friendly name; other threads use their managed name or id.
		/// </summary>
		private static string ResolveThreadName()
		{
			var thread = Thread.CurrentThread;

			if (thread.ManagedThreadId == 1)
				return "Main Thread";

			if (!string.IsNullOrEmpty(thread.Name))
				return thread.Name;

			return $"Thread {thread.ManagedThreadId}";
		}

		private static uint CategoryToColor(
			string category)
		{			if (string.IsNullOrEmpty(category))
				return Colors.Default;

			// Simple hash-based color assignment for consistent category colors
			uint hash = 0;
			foreach (char c in category)
				hash = hash * 31 + c;

			// Map to a pleasant hue range (avoid too dark / too light)
			uint hue = hash % 360;
			return HsvToRgb(hue / 360f, 0.7f, 0.9f);
		}

		private static uint HsvToRgb(
			float h,
			float s,
			float v)
		{
			float c = v * s;
			float x = c * (1 - Math.Abs((h * 6) % 2 - 1));
			float m = v - c;

			float r, g, b;

			if (h < 1f / 6f) { r = c; g = x; b = 0; }
			else if (h < 2f / 6f) { r = x; g = c; b = 0; }
			else if (h < 3f / 6f) { r = 0; g = c; b = x; }
			else if (h < 4f / 6f) { r = 0; g = x; b = c; }
			else if (h < 5f / 6f) { r = x; g = 0; b = c; }
			else { r = c; g = 0; b = x; }

			uint ri = (uint)((r + m) * 255);
			uint gi = (uint)((g + m) * 255);
			uint bi = (uint)((b + m) * 255);

			return (ri << 16) | (gi << 8) | bi;
		}
	}
}
