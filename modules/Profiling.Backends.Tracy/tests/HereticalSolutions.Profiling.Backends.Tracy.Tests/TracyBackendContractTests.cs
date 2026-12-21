using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using HereticalSolutions.Profiling;
using HereticalSolutions.Profiling.Backends.Tracy.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Profiling.Backends.Tracy.Tests
{
	/// <summary>
	/// Contract-shape and guard-path tests for the Tracy backend surface. These
	/// run with or without the TracyClient native: when the native is absent
	/// every backend surface degrades to a safe no-op, and the assertions below
	/// hold in both states (the state-dependent ones assert the degradation
	/// wiring itself). The native-dependent call surface is exercised by
	/// <see cref="TracyNativeSurfaceTests"/>, which skips cleanly without a
	/// loadable native.
	/// </summary>
	[TestFixture]
	public class TracyBackendContractTests
	{
		[Test]
		public void TracyBackend_ImplementsTheLandedBackendContract()
		{
			Assert.IsTrue(
				typeof(IProfilerBackend).IsAssignableFrom(typeof(TracyBackend)),
				"TracyBackend must implement the landed IProfilerBackend contract.");
		}

		[Test]
		public void TracyBackend_BackendName_IsTracy()
		{
			Assert.AreEqual("Tracy", new TracyBackend().BackendName);
		}

		[Test]
		public void TracyBackend_IsAvailable_MirrorsNativeAvailability()
		{
			var backend = new TracyBackend();

			Assert.AreEqual(TracyNative.IsAvailable, backend.IsAvailable);

			if (TracyNative.IsAvailable)
				Assert.IsNull(backend.UnavailableReason);
			else
				Assert.IsNotEmpty(backend.UnavailableReason);
		}

		[Test]
		public void TracyBackend_Colors_MatchTheSourcePalette()
		{
			Assert.AreEqual(0u, TracyBackend.Colors.Default);
			Assert.AreEqual(0x00FF00u, TracyBackend.Colors.Green);
			Assert.AreEqual(0xFF0000u, TracyBackend.Colors.Red);
			Assert.AreEqual(0x0000FFu, TracyBackend.Colors.Blue);
			Assert.AreEqual(0xFFFF00u, TracyBackend.Colors.Yellow);
			Assert.AreEqual(0x00FFFFu, TracyBackend.Colors.Cyan);
			Assert.AreEqual(0xFF00FFu, TracyBackend.Colors.Magenta);
			Assert.AreEqual(0xFFA500u, TracyBackend.Colors.Orange);
			Assert.AreEqual(0x800080u, TracyBackend.Colors.Purple);
		}

		[Test]
		public void TracyPlotFormat_EnumValuesMatchTheTracyAbi()
		{
			// Mirrors Tracy's TracyPlotFormatEnum; the ordering is the ABI contract.
			Assert.AreEqual(0, (int)TracyNative.TracyPlotFormat.Number);
			Assert.AreEqual(1, (int)TracyNative.TracyPlotFormat.Memory);
			Assert.AreEqual(2, (int)TracyNative.TracyPlotFormat.Percentage);
			Assert.AreEqual(3, (int)TracyNative.TracyPlotFormat.Watt);
		}

		[Test]
		public void ZoneContext_PacksIdAndActiveIntoThePackedValue()
		{
			TracyNative.ZoneContext packed = TracyNative.ZoneContext.Pack(42, 1);

			Assert.AreEqual((1ul << 32) | 42ul, packed.Raw);
			Assert.AreEqual(42u, packed.Id);
			Assert.AreEqual(1, packed.Active);
			Assert.IsTrue(packed.IsValid);

			TracyNative.ZoneContext inactive = TracyNative.ZoneContext.Pack(7, 0);

			Assert.IsFalse(inactive.IsValid);
			Assert.IsFalse(default(TracyNative.ZoneContext).IsValid);
		}

		[Test]
		public void TracyCapabilities_ReportAKnownPlatformAndActionableSummary()
		{
			string platform = TracyCapabilities.Platform;

			Assert.IsTrue(
				new[] { "Linux", "Windows", "macOS", "Unknown" }.Contains(platform),
				$"Platform must be a known value, was '{platform}'.");

			Assert.AreEqual(
				TracyCapabilities.SamplingBlocker == null,
				TracyCapabilities.SamplingLikelyWorks);

			Assert.GreaterOrEqual(TracyCapabilities.PerfEventParanoid, -1);

			Assert.IsTrue(TracyCapabilities.Describe().StartsWith("[Tracy] Sampling:"));

			TracyCapabilities.Refresh();

			Assert.IsTrue(TracyCapabilities.Describe().StartsWith("[Tracy] Sampling:"));
		}

		[Test]
		public void TracyLock_LifecycleIsSafeAndRegistrationMirrorsNativeAvailability()
		{
			var gate = new object();

			using (var tracyLock = new TracyLock("contract-lifecycle-lock"))
			{
				// LockAnnounce returns a zero handle exactly when the native is
				// unavailable (the name is non-null here).
				Assert.AreEqual(TracyNative.IsAvailable, tracyLock.IsRegistered);

				tracyLock.BeforeLock();
				tracyLock.AfterLock();
				tracyLock.Mark();
				tracyLock.AfterTryLock(true);
				tracyLock.AfterTryLock(false);
				tracyLock.AfterUnlock();

				using (tracyLock.Lock(gate))
				{
					Assert.IsTrue(Monitor.IsEntered(gate));
				}

				Assert.IsFalse(Monitor.IsEntered(gate));
			}
		}

		[Test]
		public void TracyLock_DisposeIsIdempotent()
		{
			var tracyLock = new TracyLock("contract-idempotent-lock");

			tracyLock.Dispose();
			tracyLock.Dispose();

			Assert.IsFalse(tracyLock.IsRegistered);
		}

		[Test]
		public void TracyGpuContext_KeepsItsIdAndLifecycleIsSafe()
		{
			byte id = 3;

			var context = new TracyGpuContext("contract-gpu", 1.0f, id, 0);

			try
			{
				Assert.AreEqual(id, context.ContextId);

				context.Calibrate(100, 50);
				context.EmitZone("contract-gpu-zone", 10, 20, 1);
				context.BeginZone("contract-gpu-zone", 2);
				context.EndZone(2);
				context.EmitTime(30, 2);
			}
			finally
			{
				context.Dispose();
				context.Dispose();
			}

			Assert.AreEqual(id, context.ContextId);
		}

		[Test]
		public void TracyTrackedAllocationAndMemoryTracking_LifecycleIsSafe()
		{
			IntPtr identifier = (IntPtr)0x1234;

			using (TracyTrackedAllocation.Alloc(identifier, 64, "contract-tracked"))
			{
			}

			TracyMemoryTracking.TrackAllocation(identifier, 64);
			TracyMemoryTracking.TrackFree(identifier);
			TracyMemoryTracking.TrackAllocation(identifier, 64, "contract-tracked-named");
			TracyMemoryTracking.TrackFree(identifier, "contract-tracked-named");
		}

		[Test]
		public void TracyThreadScope_ConstructorIsSafeForNamedAndBlankNames()
		{
			using (new TracyThreadScope("contract-thread"))
			using (new TracyThreadScope(""))
			using (new TracyThreadScope(null))
			{
			}
		}

		[Test]
		public void TracyCounters_UpdateSurfaceIsSafe()
		{
			TracyCounters.Register("contract-counter", TracyNative.TracyPlotFormat.Number, false, true, 0);
			TracyCounters.Register("contract-counter"); // Already registered — no-op.
			TracyCounters.Set("contract-counter", 1.5);
			TracyCounters.Set("contract-counter-long", 7L);
			TracyCounters.SetBytes("contract-counter-bytes", 4096L);
			TracyCounters.SetPercent("contract-counter-percent", 42.0);
			TracyCounters.Add("contract-counter-accumulator", 2.0);
			TracyCounters.Add("contract-counter-accumulator", 3.0);
			TracyCounters.ResetAccumulator("contract-counter-accumulator");

			// Source behavior pins: an empty name skips registration but the plot
			// call passes through; a null name is fully ignored.
			TracyCounters.Set("", 1.0);
			TracyCounters.Add(null, 1.0);

			TracyCounters.ResetRegistrations();
		}

		[Test]
		public void TracyBackend_MarkerAndFrameLifecycleIsSafeWithoutOrWithNative()
		{
			var backend = new TracyBackend();
			var marker = new FakeMarker("contract-marker", "Contract");
			var history = new FakeFrameHistory(
				new FrameSnapshot
				{
					FrameNumber = 1,
					FrameTimeMs = 16.67,
					Markers = Array.Empty<MarkerSnapshot>()
				});
			var session = new FakeSession(history);

			for (int i = 0; i < 3; i++)
			{
				backend.OnMarkerBegin(marker);
				backend.OnMarkerEnd(marker, 1.5 + i, 1024L * (i + 1));
			}

			// Unbalanced end without a matching begin — skipped, never throws.
			backend.OnMarkerEnd(marker, 1.0, 0L);

			backend.OnFrameEnd(session);
			backend.OnFrameEnd(null); // Null session — frame history guarded.
		}

		[Test]
		public void TracyBackend_InitializeThreadAndConnectionQueryAreSafe()
		{
			TracyBackend.InitializeThread();
			TracyBackend.InitializeThread("contract-main");

			Assert.AreEqual(TracyNative.IsConnected(), TracyBackend.IsConnected());
		}

		[Test]
		public void GpuContextNameEntryPoint_IsNeverDeclaredAsAPInvoke()
		{
			// The version-locked Tracy 0.11.1 viewer segfaults when GPU context
			// NAMES are sent; the binding must never declare or call that entry
			// point (GPU contexts use ids only). This pins the workaround: no
			// method named ___tracy_emit_gpu_context_name may exist anywhere in
			// the module assembly.
			Assembly assembly = typeof(TracyBackend).Assembly;

			foreach (Type type in assembly.GetTypes())
			{
				foreach (MethodInfo method in type.GetMethods(
					BindingFlags.Public |
					BindingFlags.NonPublic |
					BindingFlags.Instance |
					BindingFlags.Static |
					BindingFlags.DeclaredOnly))
				{
					Assert.AreNotEqual(
						"___tracy_emit_gpu_context_name",
						method.Name,
						$"Type {type.FullName} must not declare the segfaulting entry point.");
				}
			}
		}
	}
}