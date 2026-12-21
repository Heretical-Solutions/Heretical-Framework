using NUnit.Framework;

namespace HereticalSolutions.Profiling.Tests
{
	/// <summary>
	/// Session isolation: multiple sessions are independent. Snapshot does not
	/// destroy data. Reset clears data.
	/// </summary>
	[TestFixture]
	public class SessionTests
	{
		[Test]
		public void MultipleSessions_AreIndependent()
		{
			using var sessionA = new ProfilerSession();
			using var sessionB = new ProfilerSession();

			var markerA = sessionA.GetOrCreateMarker("Shared");
			var markerB = sessionB.GetOrCreateMarker("Shared");

			Assert.AreNotSame(markerA, markerB);

			using (markerA.Begin())
			{
				System.Threading.Thread.SpinWait(1000);
			}

			Assert.AreEqual(1, markerA.TotalCalls);
			Assert.AreEqual(0, markerB.TotalCalls);
		}

		[Test]
		public void Snapshot_DoesNotClearData()
		{
			using var session = new ProfilerSession();
			var marker = session.GetOrCreateMarker("Test");

			using (marker.Begin())
			{
				System.Threading.Thread.SpinWait(1000);
			}

			var snapshot1 = session.Snapshot();
			var snapshot2 = session.Snapshot();

			// Both snapshots should see the same data
			Assert.AreEqual(1, snapshot1.Markers["Test"].TotalCalls);
			Assert.AreEqual(1, snapshot2.Markers["Test"].TotalCalls);

			// Original marker should still have data
			Assert.AreEqual(1, marker.TotalCalls);
		}

		[Test]
		public void Reset_ClearsAllData()
		{
			using var session = new ProfilerSession();
			var marker = session.GetOrCreateMarker("Test");

			using (marker.Begin())
			{
				System.Threading.Thread.SpinWait(1000);
			}

			Assert.AreEqual(1, marker.TotalCalls);

			session.Reset();

			Assert.AreEqual(0, marker.TotalCalls);
			Assert.AreEqual(0.0, marker.TotalElapsedMs);
			Assert.AreEqual(0, marker.TotalAllocatedBytes);
		}

		[Test]
		public void Reset_KeepsMarkersRegistered()
		{
			using var session = new ProfilerSession();
			session.GetOrCreateMarker("A");
			session.GetOrCreateMarker("B");

			session.Reset();

			Assert.AreEqual(2, session.Markers.Count);
		}

		[Test]
		public void EndFrame_WithoutBeginFrame_Throws()
		{
			using var session = new ProfilerSession();

			Assert.Throws<ProfilingSessionException>(() => session.EndFrame());
		}

		[Test]
		public void BeginFrame_EndFrame_UpdatesFrameHistory()
		{
			using var session = new ProfilerSession();
			var marker = session.GetOrCreateMarker("Test");

			session.BeginFrame();

			using (marker.Begin())
			{
				System.Threading.Thread.SpinWait(1000);
			}

			session.EndFrame();

			Assert.AreEqual(1, session.FrameHistory.Count);

			var frame = session.FrameHistory.GetFrame(0);
			Assert.AreEqual(1, frame.FrameNumber);
			Assert.Greater(frame.FrameTimeMs, 0.0);
		}

		[Test]
		public void EndFrame_RotatesLastFrameData()
		{
			using var session = new ProfilerSession();
			var marker = session.GetOrCreateMarker("Test");

			// Frame 1
			session.BeginFrame();
			using (marker.Begin())
			{
				System.Threading.Thread.SpinWait(1000);
			}
			session.EndFrame();

			Assert.AreEqual(1, marker.LastFrameCalls);
			Assert.Greater(marker.LastFrameElapsedMs, 0.0);

			// Frame 2 — no marker usage
			session.BeginFrame();
			session.EndFrame();

			Assert.AreEqual(0, marker.LastFrameCalls);
			Assert.AreEqual(0.0, marker.LastFrameElapsedMs);
		}

		[Test]
		public void DisposedSession_ThrowsOnAccess()
		{
			var session = new ProfilerSession();
			session.Dispose();

			Assert.Throws<System.ObjectDisposedException>(
				() => session.GetOrCreateMarker("Test"));
		}

		[Test]
		public void AddBackend_IncreasesBackendCount()
		{
			using var session = new ProfilerSession();
			Assert.AreEqual(0, session.Backends.Count);

			session.AddBackend(new AggregateBackend());
			Assert.AreEqual(1, session.Backends.Count);
		}

		[Test]
		public void RemoveBackend_DecreasesBackendCount()
		{
			using var session = new ProfilerSession();
			var backend = new AggregateBackend();

			session.AddBackend(backend);
			Assert.AreEqual(1, session.Backends.Count);

			Assert.IsTrue(session.RemoveBackend(backend));
			Assert.AreEqual(0, session.Backends.Count);
		}

		[Test]
		public void AddBackend_DuplicateIsIgnored()
		{
			using var session = new ProfilerSession();
			var backend = new AggregateBackend();

			session.AddBackend(backend);
			session.AddBackend(backend);

			Assert.AreEqual(1, session.Backends.Count);
		}
	}
}
