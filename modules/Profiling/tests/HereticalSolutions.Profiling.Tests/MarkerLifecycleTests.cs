using System.Threading;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.Tests
{
	/// <summary>
	/// Marker lifecycle: creation, begin/end, nesting, disposal.
	/// </summary>
	[TestFixture]
	public class MarkerLifecycleTests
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
		public void GetOrCreateMarker_ReturnsSameInstanceForSameName()
		{
			var a = session.GetOrCreateMarker("Test");
			var b = session.GetOrCreateMarker("Test");

			Assert.AreSame(a, b);
		}

		[Test]
		public void GetOrCreateMarker_ReturnsDifferentInstancesForDifferentNames()
		{
			var a = session.GetOrCreateMarker("A");
			var b = session.GetOrCreateMarker("B");

			Assert.AreNotSame(a, b);
		}

		[Test]
		public void GetOrCreateMarker_SetsNameAndCategory()
		{
			var marker = session.GetOrCreateMarker("Physics.Simulate", "Physics");

			Assert.AreEqual("Physics.Simulate", marker.Name);
			Assert.AreEqual("Physics", marker.Category);
		}

		[Test]
		public void GetOrCreateMarker_DefaultCategoryIsEmpty()
		{
			var marker = session.GetOrCreateMarker("Test");

			Assert.AreEqual(string.Empty, marker.Category);
		}

		[Test]
		public void Begin_End_RecordsElapsedTime()
		{
			var marker = session.GetOrCreateMarker("Test");

			using (marker.Begin())
			{
				Thread.SpinWait(10000); // ~10μs
			}

			Assert.Greater(marker.TotalElapsedMs, 0.0);
			Assert.AreEqual(1, marker.TotalCalls);
		}

		[Test]
		public void Begin_End_MultipleTimes_Accumulates()
		{
			var marker = session.GetOrCreateMarker("Test");

			for (int i = 0; i < 5; i++)
			{
				using (marker.Begin())
				{
					Thread.SpinWait(1000);
				}
			}

			Assert.AreEqual(5, marker.TotalCalls);
			Assert.Greater(marker.TotalElapsedMs, 0.0);
		}

		[Test]
		public void NestedScopes_BothRecordTime()
		{
			var outer = session.GetOrCreateMarker("Outer");
			var inner = session.GetOrCreateMarker("Inner");

			using (outer.Begin())
			{
				Thread.SpinWait(5000);

				using (inner.Begin())
				{
					Thread.SpinWait(5000);
				}
			}

			Assert.AreEqual(1, outer.TotalCalls);
			Assert.AreEqual(1, inner.TotalCalls);
			Assert.Greater(outer.TotalElapsedMs, 0.0);
			Assert.Greater(inner.TotalElapsedMs, 0.0);
			// Outer should take at least as long as inner
			Assert.GreaterOrEqual(outer.TotalElapsedMs, inner.TotalElapsedMs);
		}

		[Test]
		public void Scope_DisposeIsIdempotent()
		{
			var marker = session.GetOrCreateMarker("Test");

			var scope = marker.Begin();
			Thread.SpinWait(1000);
			scope.Dispose();
			scope.Dispose(); // Should not double-count

			Assert.AreEqual(1, marker.TotalCalls);
		}

		[Test]
		public void Begin_WhenSessionDisabled_ReturnsNoOpScope()
		{
			session.IsEnabled = false;

			var marker = session.GetOrCreateMarker("Test");

			using (marker.Begin())
			{
				Thread.SpinWait(10000);
			}

			Assert.AreEqual(0, marker.TotalCalls);
			Assert.AreEqual(0.0, marker.TotalElapsedMs);
		}

		[Test]
		public void Markers_AreRegisteredInSession()
		{
			session.GetOrCreateMarker("A");
			session.GetOrCreateMarker("B");
			session.GetOrCreateMarker("C");

			Assert.AreEqual(3, session.Markers.Count);
			Assert.IsTrue(session.Markers.ContainsKey("A"));
			Assert.IsTrue(session.Markers.ContainsKey("B"));
			Assert.IsTrue(session.Markers.ContainsKey("C"));
		}
	}
}
