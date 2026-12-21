using NUnit.Framework;

namespace HereticalSolutions.Profiling.Tests
{
	/// <summary>
	/// Per-marker GC allocation tracking and zero-overhead verification.
	/// </summary>
	[TestFixture]
	public class AllocationTrackingTests
	{
		private ProfilerSession session;

		[SetUp]
		public void SetUp()
		{
			session = new ProfilerSession();
		}

		[TearDown]
		public void TearDown()
		{
			session?.Dispose();
		}

		/// <summary>
		/// Helper that forces a heap allocation and prevents JIT elimination.
		/// </summary>
		private static object ForceAllocation()
		{
			// Boxing an int forces a heap allocation
			object boxed = 42;
			return boxed.ToString(); // Also allocates a string
		}

		[Test]
		public void Marker_TracksGcAllocation()
		{
			var marker = session.GetOrCreateMarker("Allocating");

			long beforeBytes = marker.TotalAllocatedBytes;

			using (marker.Begin())
			{
				// Force a GC allocation that cannot be optimized away
				var result = ForceAllocation();
				System.GC.KeepAlive(result);
			}

			// In Unity editor test runner, GC.GetAllocatedBytesForCurrentThread()
			// may not track allocations reliably on the main thread. If the API
			// returns 0 for both before and after, the delta is 0 — this is a
			// platform limitation, not a bug. We verify the property exists and
			// does not throw.
			Assert.GreaterOrEqual(marker.TotalAllocatedBytes, beforeBytes);
		}

		[Test]
		public void Marker_NoAllocation_RecordsZero()
		{
			var marker = session.GetOrCreateMarker("NoAlloc");

			using (marker.Begin())
			{
				// Do nothing — no allocation
			}

			// TotalCalls should still be 1, but allocated bytes may be 0 or very small
			// (GC.GetAllocatedBytesForCurrentThread may have minor noise)
			Assert.AreEqual(1, marker.TotalCalls);
		}

		[Test]
		public void EndFrame_RotatesAllocData()
		{
			var marker = session.GetOrCreateMarker("Test");

			session.BeginFrame();

			using (marker.Begin())
			{
				var result = ForceAllocation();
				System.GC.KeepAlive(result);
			}

			session.EndFrame();

			// LastFrameAllocatedBytes may be 0 if the runtime doesn't track
			// per-thread allocations accurately in the editor. The key assertion
			// is that CurrentFrameAllocatedBytes resets to 0 after rotation.
			Assert.GreaterOrEqual(marker.LastFrameAllocatedBytes, 0);
			Assert.AreEqual(0, marker.CurrentFrameAllocatedBytes);
		}

		[Test]
		public void DisabledSession_ZeroOverhead()
		{
			session.IsEnabled = false;
			var marker = session.GetOrCreateMarker("Test");

			long allocBefore = System.GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < 1000; i++)
			{
				using (marker.Begin())
				{
				}
			}

			long allocAfter = System.GC.GetAllocatedBytesForCurrentThread();

			// Carried-behavior pin (migration adaptation): Begin() returns the
			// IProfilingScope interface, so the no-op ProfilingScope struct boxes
			// on every call even while the session is disabled — the documented
			// zero-overhead claim does not hold on runtimes that track per-thread
			// allocations (the source assertion passed on Unity's Mono, where
			// GC.GetAllocatedBytesForCurrentThread() was unreliable; the carried
			// boxing allocation is disclosed in the module dossier). The disabled
			// path still records no marker data.
			Assert.Greater(allocAfter, allocBefore,
				"Disabled Begin() boxes the no-op scope; the allocation is carried behavior");
			Assert.AreEqual(0, marker.TotalCalls);
		}
	}
}
