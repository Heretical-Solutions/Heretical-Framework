using NUnit.Framework;

namespace HereticalSolutions.Profiling.Tests
{
	/// <summary>
	/// Unboxed-scope overload verification (owner-approved batch-6 remediation,
	/// 2026-12-17). The interface-returning <see cref="IProfilingMarker.Begin"/>
	/// boxes the <see cref="ProfilingScope"/> struct on every call; the concrete
	/// <see cref="IProfilingMarker.BeginUnboxed"/> /
	/// <see cref="IProfilingMarker.BeginLightweightUnboxed"/> overloads return the
	/// struct by value and must not allocate, while recording identical data.
	/// </summary>
	[TestFixture]
	public class UnboxedScopeTests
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

		[Test]
		public void DisabledSession_BeginUnboxed_DoesNotAllocate()
		{
			session.IsEnabled = false;
			var marker = session.GetOrCreateMarker("Test");

			// Warm up the JIT so compilation allocations are not measured.
			for (int i = 0; i < 50; i++)
			{
				using (marker.BeginUnboxed())
				{
				}
			}

			long before = System.GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < 1000; i++)
			{
				using (marker.BeginUnboxed())
				{
				}
			}
			long after = System.GC.GetAllocatedBytesForCurrentThread();

			Assert.AreEqual(before, after,
				"BeginUnboxed() on a disabled session must not allocate (the struct is returned by value); the interface Begin() boxes ~40 bytes/call.");
			Assert.AreEqual(0, marker.TotalCalls,
				"The disabled path records no marker data.");
		}

		[Test]
		public void DisabledSession_BeginBoxesWhileBeginUnboxedDoesNot()
		{
			session.IsEnabled = false;
			var marker = session.GetOrCreateMarker("Test");

			for (int i = 0; i < 50; i++)
			{
				using (marker.Begin())
				{
				}
				using (marker.BeginUnboxed())
				{
				}
			}

			long beforeBegin = System.GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < 1000; i++)
			{
				using (marker.Begin())
				{
				}
			}
			long afterBegin = System.GC.GetAllocatedBytesForCurrentThread();

			long beforeUnboxed = System.GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < 1000; i++)
			{
				using (marker.BeginUnboxed())
				{
				}
			}
			long afterUnboxed = System.GC.GetAllocatedBytesForCurrentThread();

			Assert.Greater(afterBegin, beforeBegin,
				"Carried behavior: the interface-returning Begin() boxes the no-op scope.");
			Assert.AreEqual(beforeUnboxed, afterUnboxed,
				"Fix: BeginUnboxed() returns the struct by value and must not allocate.");
		}

		[Test]
		public void DisabledSession_BeginLightweightUnboxed_DoesNotAllocate()
		{
			session.IsEnabled = false;
			var marker = session.GetOrCreateMarker("Test");

			for (int i = 0; i < 50; i++)
			{
				using (marker.BeginLightweightUnboxed())
				{
				}
			}

			long before = System.GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < 1000; i++)
			{
				using (marker.BeginLightweightUnboxed())
				{
				}
			}
			long after = System.GC.GetAllocatedBytesForCurrentThread();

			Assert.AreEqual(before, after,
				"BeginLightweightUnboxed() on a disabled session must not allocate.");
			Assert.AreEqual(0, marker.TotalCalls);
		}

		[Test]
		public void EnabledSession_BeginUnboxed_RecordsSameDataAsBegin()
		{
			var marker = session.GetOrCreateMarker("Test");

			using (marker.Begin())
			{
			}

			long callsAfterBegin = marker.TotalCalls;
			long elapsedAfterBegin = marker.TotalElapsedMs > 0 ? 1 : 0;

			using (marker.BeginUnboxed())
			{
			}

			Assert.AreEqual(callsAfterBegin + 1, marker.TotalCalls,
				"BeginUnboxed() records a completed scope just like Begin().");
			Assert.Greater(marker.TotalElapsedMs, 0.0,
				"BeginUnboxed() accumulates elapsed time.");
			Assert.AreEqual(1, elapsedAfterBegin);
		}

		[Test]
		public void EnabledSession_BeginUnboxed_HoldsStructWithoutCastingToInterface()
		{
			var marker = session.GetOrCreateMarker("Test");

			// Compile-time + run-time proof the scope is held as the struct:
			// assigning to a ProfilingScope variable requires the value-type return.
			ProfilingScope scope = marker.BeginUnboxed();
			Assert.AreNotEqual(default(ProfilingScope), scope,
				"An enabled-session unboxed scope carries a begin timestamp.");
			scope.Dispose();

			Assert.AreEqual(1, marker.TotalCalls,
				"Disposing the struct scope records the completed scope.");
		}

		[Test]
		public void EnabledSession_BeginLightweightUnboxed_RecordsScope()
		{
			var marker = session.GetOrCreateMarker("Test");

			using (marker.BeginLightweightUnboxed())
			{
			}

			Assert.AreEqual(1, marker.TotalCalls,
				"BeginLightweightUnboxed() records the completed scope (counters accumulate per the carried behavior).");
		}
	}
}