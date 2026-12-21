using System.Collections.Generic;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.Tests
{
	/// <summary>
	/// Backend chain: events forwarded to all backends, unavailable backends
	/// skipped, backend lifecycle.
	/// </summary>
	[TestFixture]
	public class BackendChainTests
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
		public void MarkerBegin_NotifiesAllAvailableBackends()
		{
			var tracker = new TrackingBackend();
			session.AddBackend(tracker);

			var marker = session.GetOrCreateMarker("Test");

			using (marker.Begin())
			{
			}

			Assert.AreEqual(1, tracker.BeginCalls);
		}

		[Test]
		public void MarkerEnd_NotifiesAllAvailableBackends()
		{
			var tracker = new TrackingBackend();
			session.AddBackend(tracker);

			var marker = session.GetOrCreateMarker("Test");

			using (marker.Begin())
			{
			}

			Assert.AreEqual(1, tracker.EndCalls);
			Assert.Greater(tracker.LastElapsedMs, 0.0);
		}

		[Test]
		public void FrameEnd_NotifiesAllAvailableBackends()
		{
			var tracker = new TrackingBackend();
			session.AddBackend(tracker);

			session.BeginFrame();
			session.EndFrame();

			Assert.AreEqual(1, tracker.FrameEndCalls);
		}

		[Test]
		public void UnavailableBackend_IsSkipped()
		{
			var tracker = new TrackingBackend { IsAvailable = false };
			session.AddBackend(tracker);

			var marker = session.GetOrCreateMarker("Test");

			using (marker.Begin())
			{
			}

			Assert.AreEqual(0, tracker.BeginCalls);
			Assert.AreEqual(0, tracker.EndCalls);
		}

		[Test]
		public void RemovedBackend_ReceivesNoMoreEvents()
		{
			var tracker = new TrackingBackend();
			session.AddBackend(tracker);

			var marker = session.GetOrCreateMarker("Test");

			using (marker.Begin())
			{
			}

			Assert.AreEqual(1, tracker.EndCalls);

			session.RemoveBackend(tracker);

			using (marker.Begin())
			{
			}

			Assert.AreEqual(1, tracker.EndCalls); // No additional call
		}

		[Test]
		public void MultipleBackends_AllReceiveEvents()
		{
			var trackerA = new TrackingBackend();
			var trackerB = new TrackingBackend();

			session.AddBackend(trackerA);
			session.AddBackend(trackerB);

			var marker = session.GetOrCreateMarker("Test");

			using (marker.Begin())
			{
			}

			Assert.AreEqual(1, trackerA.BeginCalls);
			Assert.AreEqual(1, trackerB.BeginCalls);
			Assert.AreEqual(1, trackerA.EndCalls);
			Assert.AreEqual(1, trackerB.EndCalls);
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
			public int FrameEndCalls;
			public double LastElapsedMs;
			public long LastAllocatedBytes;

			public void OnMarkerBegin(IProfilingMarker marker)
			{
				BeginCalls++;
			}

			public void OnMarkerEnd(IProfilingMarker marker, double elapsedMs, long allocatedBytes)
			{
				EndCalls++;
				LastElapsedMs = elapsedMs;
				LastAllocatedBytes = allocatedBytes;
			}

			public void OnFrameEnd(IProfilerSession session)
			{
				FrameEndCalls++;
			}
		}
	}
}
