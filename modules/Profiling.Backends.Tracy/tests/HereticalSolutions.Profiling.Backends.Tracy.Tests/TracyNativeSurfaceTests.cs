using System;
using HereticalSolutions.Profiling.Backends.Tracy.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Profiling.Backends.Tracy.Tests
{
	/// <summary>
	/// Native-dependent tests exercising the real TracyClient call surface the
	/// backend uses: the zones/sources/frames-marks path, plots, messages,
	/// named memory, lockable contexts, and GPU contexts (ids only — the
	/// segfaulting GPU-context-name entry point is never declared). The suite
	/// clean-skips when no TracyClient native is loadable on this RID. No Tracy
	/// GUI is attached, so emission stays disconnected and the client discards
	/// the data; every assertion is about handle validity and crash-freedom.
	/// </summary>
	[TestFixture]
	public class TracyNativeSurfaceTests
	{
		[Test]
		public void Native_ExercisesTheFullBackendCallPattern()
		{
			if (!TracyNative.IsAvailable)
				Assert.Pass("TracyClient native not loadable on this host — skipping.");

			// Thread registration + zone path (the exact backend pattern).
			TracyNative.InitThread("native-surface-thread");

			ulong srcloc = TracyNative.GetSourceLocation("native-surface-zone");

			Assert.AreNotEqual(0ul, srcloc);

			TracyNative.ZoneContext ctx = TracyNative.BeginZone("native-surface-zone", 0x00FF00);

			Assert.IsTrue(ctx.IsValid);

			TracyNative.ZoneValue(ctx, 4096);
			TracyNative.ZoneName(ctx, "native-surface-renamed");
			TracyNative.ZoneText(ctx, "native-surface-text");
			TracyNative.ZoneColor(ctx, 0xFF0000);
			TracyNative.EndZone(ctx);

			// Using-scope form; disposing an invalid context is a no-op.
			using (TracyNative.ZoneContext scoped = TracyNative.BeginZone("native-surface-scoped"))
			{
				Assert.IsTrue(scoped.IsValid);
			}

			default(TracyNative.ZoneContext).Dispose();

			// Frames.
			TracyNative.FrameMark();
			TracyNative.FrameMarkNamed("native-surface-named-frame");
			TracyNative.FrameMarkStart("native-surface-interval");
			TracyNative.FrameMarkEnd("native-surface-interval");

			// Plots.
			TracyNative.PlotConfig(
				"native-surface-plot",
				TracyNative.TracyPlotFormat.Number,
				step: false,
				fill: true,
				color: 0xFF8000);
			TracyNative.Plot("native-surface-plot", 1.5);
			TracyNative.Plot("native-surface-plot", 2L);
			TracyNative.PlotConfig("native-surface-plot-int", TracyNative.TracyPlotFormat.Number);
			TracyNative.Plot("native-surface-plot-int", 3L);

			// Messages + app info.
			TracyNative.EmitMessage("native-surface-message");
			TracyNative.EmitMessage("native-surface-colored", 0x00FF00);
			TracyNative.AppInfo("native-surface-appinfo");

			// Plain + named memory (the pointer is a stable identifier, never
			// dereferenced by the client).
			IntPtr identifier = (IntPtr)0x5678;

			TracyNative.MemoryAlloc(identifier, 64);
			TracyNative.MemoryFree(identifier);
			TracyNative.MemoryAllocNamed(identifier, 64, "native-surface-named");
			TracyNative.MemoryFreeNamed(identifier, "native-surface-named");

			// Lockable contexts.
			IntPtr lockHandle = TracyNative.LockAnnounce("native-surface-lock");

			Assert.AreNotEqual(IntPtr.Zero, lockHandle);

			TracyNative.LockBeforeLock(lockHandle);
			TracyNative.LockAfterLock(lockHandle);
			TracyNative.LockMark(lockHandle);
			TracyNative.LockAfterUnlock(lockHandle);
			TracyNative.LockAfterTryLock(lockHandle, true);
			TracyNative.LockTerminate(lockHandle);

			// GPU contexts — ids only. The name argument is accepted and ignored
			// (the segfaulting name entry point is never declared or called).
			byte contextId = 5;

			TracyNative.GpuNewContext(contextId, 0, 1.0f, "ignored-name", 0);
			TracyNative.GpuCalibration(contextId, 100, 50);

			ulong gpuSrcloc = TracyNative.GetSourceLocation("native-surface-gpu-zone");

			Assert.AreNotEqual(0ul, gpuSrcloc);

			TracyNative.GpuZoneBegin(gpuSrcloc, 7, contextId);
			TracyNative.GpuZoneEnd(7, contextId);
			TracyNative.GpuTime(200, 7, contextId);

			// Null/blank arguments stay no-ops on every guarded surface.
			TracyNative.InitThread(null);
			TracyNative.EmitMessage(null);
			TracyNative.AppInfo(null);
			TracyNative.Plot(null, 1.0);
			TracyNative.PlotConfig(null);
			TracyNative.FrameMarkNamed(null);
			TracyNative.MemoryAllocNamed(identifier, 64, null);
			TracyNative.ZoneName(default, null);
			TracyNative.ZoneText(default, null);
			TracyNative.LockAnnounce(null);
		}

		[Test]
		public void Native_BackendMarkerAndFrameCycleRunsThroughTheRealNative()
		{
			if (!TracyNative.IsAvailable)
				Assert.Pass("TracyClient native not loadable on this host — skipping.");

			var backend = new TracyBackend();
			var marker = new FakeMarker("native-surface-marker", "NativeSurface");
			var history = new FakeFrameHistory(
				new FrameSnapshot
				{
					FrameNumber = 1,
					FrameTimeMs = 16.67,
					Markers = Array.Empty<MarkerSnapshot>()
				});
			var session = new FakeSession(history);

			TracyBackend.InitializeThread("native-surface-main");

			for (int i = 0; i < 5; i++)
			{
				backend.OnMarkerBegin(marker);
				backend.OnMarkerEnd(marker, 1.25, 2048L);
			}

			backend.OnFrameEnd(session);
			backend.OnFrameEnd(null);

			Assert.IsTrue(backend.IsAvailable);
		}

		[Test]
		public void Native_ConnectionStateIsConsistentBetweenBackendAndBinding()
		{
			if (!TracyNative.IsAvailable)
				Assert.Pass("TracyClient native not loadable on this host — skipping.");

			Assert.AreEqual(TracyNative.IsConnected(), TracyBackend.IsConnected());
		}
	}
}