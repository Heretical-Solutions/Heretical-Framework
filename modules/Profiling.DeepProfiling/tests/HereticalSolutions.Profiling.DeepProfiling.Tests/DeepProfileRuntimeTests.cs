using System;
using HereticalSolutions.Profiling;
using NUnit.Framework;

namespace HereticalSolutions.Profiling.DeepProfiling.Tests
{
	/// <summary>
	/// Pins the <see cref="DeepProfileRuntime"/> contract over a recording fake
	/// session: initialization, the disabled/null-session null-check path, and the
	/// marker-scope pass-through. The runtime holds process-wide static state and
	/// has no reset seam, so the uninitialized-state test must run first ([Order(1)])
	/// and no test may re-create that state.
	/// </summary>
	[TestFixture]
	public class DeepProfileRuntimeTests
	{
		[Test]
		[Order(1)]
		public void UninitializedRuntime_CostsOnlyANullCheck()
		{
			Assert.That(DeepProfileRuntime.Session, Is.Null);
			Assert.That(DeepProfileRuntime.IsInitialized, Is.False);
			Assert.That(DeepProfileRuntime.BeginScope("Some.Method", "Category"), Is.Null);
		}

		[Test]
		[Order(2)]
		public void Initialize_RejectsNullSession()
		{
			Assert.Throws<ArgumentNullException>(
				() => DeepProfileRuntime.Initialize(null));
		}

		[Test]
		[Order(3)]
		public void Initialize_InstallsTheSession()
		{
			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileRuntime.Initialize(session);
			Assert.That(DeepProfileRuntime.Session, Is.SameAs(session));
			Assert.That(DeepProfileRuntime.IsInitialized, Is.True);
		}

		[Test]
		[Order(4)]
		public void BeginScope_DisabledSession_ReturnsNullWithoutTouchingMarkers()
		{
			var session = new RecordingProfilerSession { IsEnabled = false };
			DeepProfileRuntime.Initialize(session);
			Assert.That(DeepProfileRuntime.BeginScope("Some.Method", "Category"), Is.Null);
			Assert.That(session.GetOrCreateMarkerCount, Is.EqualTo(0));
		}

		[Test]
		[Order(5)]
		public void BeginScope_EnabledSession_ReturnsTheMarkerScope()
		{
			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileRuntime.Initialize(session);

			var scope = DeepProfileRuntime.BeginScope("Some.Method", "Physics");

			Assert.That(scope, Is.Not.Null);
			Assert.That(session.GetOrCreateMarkerCount, Is.EqualTo(1));
			Assert.That(session.CreatedMarkers, Contains.Key("Some.Method"));
			var marker = session.CreatedMarkers["Some.Method"];
			Assert.That(marker.Category, Is.EqualTo("Physics"));
			Assert.That(marker.BeginCount, Is.EqualTo(1));
			Assert.That(((RecordingScope)scope).DisposeCount, Is.EqualTo(0));
			scope.Dispose();
			Assert.That(((RecordingScope)scope).DisposeCount, Is.EqualTo(1));
		}

		[Test]
		[Order(6)]
		public void BeginScope_DelegatesMarkerLookupEveryCall()
		{
			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileRuntime.Initialize(session);

			DeepProfileRuntime.BeginScope("Repeat.Method", "");
			DeepProfileRuntime.BeginScope("Repeat.Method", "");

			// Unlike the weaver runtime, this entry point performs no marker cache of
			// its own; every call goes through the session's GetOrCreateMarker.
			Assert.That(session.GetOrCreateMarkerCount, Is.EqualTo(2));
			Assert.That(session.CreatedMarkers.Count, Is.EqualTo(1));
		}
	}
}