using NUnit.Framework;

namespace HereticalSolutions.Profiling.Tests
{
	/// <summary>
	/// BeginLightweight scope characterization. The carried implementation
	/// accumulates the call/elapsed counters and reports the thread-cumulative
	/// allocation delta; the shipped documentation was rewritten at integration
	/// (owner-approved) to describe this carried behavior honestly, and the
	/// originally documented skip (allocation measurement + counter
	/// accumulation) is recorded as a deferred implementation decision in the
	/// module dossier. These tests pin the carried behavior.
	/// </summary>
	[TestFixture]
	public class LightweightScopeTests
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
		public void BeginLightweight_NotifiesBackends()
		{
			var tracker = new TrackingBackend();
			session.AddBackend(tracker);

			var marker = session.GetOrCreateMarker("Lightweight");

			using (marker.BeginLightweight())
			{
			}

			Assert.AreEqual(1, tracker.BeginCalls);
			Assert.AreEqual(1, tracker.EndCalls);
			Assert.Greater(tracker.LastElapsedMs, 0.0);
		}

		[Test]
		public void BeginLightweight_DisabledSession_ReturnsNoOpScope()
		{
			session.IsEnabled = false;

			var tracker = new TrackingBackend();
			session.AddBackend(tracker);

			var marker = session.GetOrCreateMarker("Lightweight");

			using (marker.BeginLightweight())
			{
			}

			Assert.AreEqual(0, tracker.BeginCalls);
			Assert.AreEqual(0, tracker.EndCalls);
			Assert.AreEqual(0, marker.TotalCalls);
		}

		[Test]
		public void BeginLightweight_DoubleDispose_IsSafe()
		{
			var marker = session.GetOrCreateMarker("Lightweight");

			var scope = marker.BeginLightweight();
			scope.Dispose();
			scope.Dispose();

			Assert.DoesNotThrow(() => scope.Dispose());
		}

		[Test]
		public void BeginLightweight_AccumulatesCounters()
		{
			var marker = session.GetOrCreateMarker("Lightweight");

			using (marker.BeginLightweight())
			{
			}

			// Carried-behavior pin: the implementation routes lightweight
			// scopes through the same counter accumulation as normal scopes.
			Assert.AreEqual(1, marker.TotalCalls);
			Assert.Greater(marker.TotalElapsedMs, 0.0);
		}

		/// <summary>
		/// Test double that records backend invocations.
		/// </summary>
		private class TrackingBackend : IProfilerBackend
		{
			public string BackendName => "Tracking";
			public bool IsAvailable { get; set; } = true;

			public int BeginCalls;
			public int EndCalls;
			public double LastElapsedMs;

			public void OnMarkerBegin(IProfilingMarker marker)
			{
				BeginCalls++;
			}

			public void OnMarkerEnd(IProfilingMarker marker, double elapsedMs, long allocatedBytes)
			{
				EndCalls++;
				LastElapsedMs = elapsedMs;
			}

			public void OnFrameEnd(IProfilerSession session)
			{
			}
		}
	}
}