using System;
using HereticalSolutions.Profiling;
using NUnit.Framework;

namespace HereticalSolutions.Profiling.DeepProfiling.Tests
{
	/// <summary>
	/// Pins the <see cref="DeepProfileWeaverRuntime"/> contract over a recording fake
	/// session: the disabled/no-session default-scope path, the lightweight-scope path,
	/// the per-thread marker cache, state refresh/shutdown, and by-reference disposal.
	/// The scope struct's inner scope is private, so every assertion goes through the
	/// fake session's marker/scope recording. Every test initializes or shuts the
	/// runtime down first, so the static state is deterministic regardless of NUnit's
	/// thread or ordering choices.
	/// </summary>
	[TestFixture]
	public class DeepProfileWeaverRuntimeTests
	{
		[SetUp]
		public void SetUp()
		{
			DeepProfileWeaverRuntime.Shutdown();
		}

		[TearDown]
		public void TearDown()
		{
			DeepProfileWeaverRuntime.Shutdown();
		}

		[Test]
		public void Begin_WithoutSession_DisposesSafely()
		{
			Assert.That(DeepProfileWeaverRuntime.Enabled, Is.False);

			var scope = DeepProfileWeaverRuntime.Begin("WeaveFixture.Targets.SomeMethod");
			Assert.DoesNotThrow(() => scope.Dispose());
			Assert.DoesNotThrow(() => DeepProfileWeaverRuntime.DisposeScope(ref scope));
		}

		[Test]
		public void Initialize_WithADisabledSession_EnablesTheRuntimeButBeginStaysGatedByTheSessionFlag()
		{
			var session = new RecordingProfilerSession { IsEnabled = false };
			DeepProfileWeaverRuntime.Initialize(session);

			// Carried behavior (recorded, not changed): Initialize enables the runtime
			// unconditionally, while Begin additionally consults the session's own
			// IsEnabled flag. Woven calls therefore stay no-ops against a disabled
			// session until the session reports enabled again.
			Assert.That(DeepProfileWeaverRuntime.Enabled, Is.True);

			DeepProfileWeaverRuntime.Begin("WeaveFixture.Targets.SomeMethod").Dispose();
			Assert.That(session.CreatedMarkers.Count, Is.EqualTo(0));

			DeepProfileWeaverRuntime.RefreshEnabledState();
			Assert.That(DeepProfileWeaverRuntime.Enabled, Is.False);

			var scope = DeepProfileWeaverRuntime.Begin("WeaveFixture.Targets.OtherMethod");
			Assert.That(session.CreatedMarkers.Count, Is.EqualTo(0));
			Assert.DoesNotThrow(() => scope.Dispose());
		}

		[Test]
		public void Begin_EnabledSession_OpensALightweightScopeOnTheCachedMarker()
		{
			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(session);
			Assert.That(DeepProfileWeaverRuntime.Enabled, Is.True);

			var scope = DeepProfileWeaverRuntime.Begin("WeaveFixture.Targets.SomeMethod");

			Assert.That(session.GetOrCreateMarkerCount, Is.EqualTo(1));
			var marker = session.CreatedMarkers["WeaveFixture.Targets.SomeMethod"];
			Assert.That(marker.Category, Is.EqualTo(string.Empty));
			Assert.That(marker.BeginLightweightCount, Is.EqualTo(1));
			Assert.That(marker.BeginCount, Is.EqualTo(0));
			Assert.That(marker.Scopes.Count, Is.EqualTo(1));
			Assert.That(marker.Scopes[0].DisposeCount, Is.EqualTo(0));

			scope.Dispose();
			Assert.That(marker.Scopes[0].DisposeCount, Is.EqualTo(1));
		}

		[Test]
		public void Begin_CachesTheMarkerPerNameOnTheThread()
		{
			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(session);

			DeepProfileWeaverRuntime.Begin("Cached.Method").Dispose();
			DeepProfileWeaverRuntime.Begin("Cached.Method").Dispose();
			DeepProfileWeaverRuntime.Begin("Other.Method").Dispose();

			Assert.That(session.GetOrCreateMarkerCount, Is.EqualTo(2));
			Assert.That(session.CreatedMarkers.Count, Is.EqualTo(2));
			Assert.That(session.CreatedMarkers["Cached.Method"].BeginLightweightCount, Is.EqualTo(2));
			Assert.That(session.CreatedMarkers["Other.Method"].BeginLightweightCount, Is.EqualTo(1));
		}

		[Test]
		public void Begin_WithCategory_RoutesThroughTheSameNameCacheAndDropsTheCategory()
		{
			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(session);

			// Carried behavior (recorded, not changed): the two-argument overload shares
			// the one-argument per-name cache, so the category argument never reaches
			// marker creation.
			DeepProfileWeaverRuntime.Begin("Categorized.Method", "Physics").Dispose();

			Assert.That(session.GetOrCreateMarkerCount, Is.EqualTo(1));
			Assert.That(session.CreatedMarkers["Categorized.Method"].Category, Is.EqualTo(string.Empty));
			Assert.That(session.CreatedMarkers["Categorized.Method"].BeginLightweightCount, Is.EqualTo(1));
		}

		[Test]
		public void RefreshEnabledState_TracksTheSessionFlag()
		{
			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(session);
			Assert.That(DeepProfileWeaverRuntime.Enabled, Is.True);
			DeepProfileWeaverRuntime.Begin("X").Dispose();
			Assert.That(session.CreatedMarkers.Count, Is.EqualTo(1));

			session.IsEnabled = false;
			DeepProfileWeaverRuntime.RefreshEnabledState();
			Assert.That(DeepProfileWeaverRuntime.Enabled, Is.False);
			DeepProfileWeaverRuntime.Begin("Y").Dispose();
			Assert.That(session.CreatedMarkers.Count, Is.EqualTo(1));

			session.IsEnabled = true;
			DeepProfileWeaverRuntime.RefreshEnabledState();
			Assert.That(DeepProfileWeaverRuntime.Enabled, Is.True);
			DeepProfileWeaverRuntime.Begin("Z").Dispose();
			Assert.That(session.CreatedMarkers.Count, Is.EqualTo(2));
			Assert.That(session.CreatedMarkers["Z"].BeginLightweightCount, Is.EqualTo(1));
		}

		[Test]
		public void Shutdown_DisablesTheRuntimeAndClearsTheSession()
		{
			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(session);
			DeepProfileWeaverRuntime.Begin("X").Dispose();
			Assert.That(session.CreatedMarkers["X"].BeginLightweightCount, Is.EqualTo(1));

			DeepProfileWeaverRuntime.Shutdown();

			Assert.That(DeepProfileWeaverRuntime.Enabled, Is.False);

			// After shutdown the runtime is in its safe default state: no new scopes.
			DeepProfileWeaverRuntime.Begin("X").Dispose();
			Assert.That(session.CreatedMarkers["X"].BeginLightweightCount, Is.EqualTo(1));
		}

		[Test]
		public void Initialize_AfterShutdown_RebuildsTheMarkerCacheAgainstTheNewSession()
		{
			var first = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(first);
			DeepProfileWeaverRuntime.Begin("X").Dispose();

			var second = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(second);
			DeepProfileWeaverRuntime.Begin("X").Dispose();

			Assert.That(first.GetOrCreateMarkerCount, Is.EqualTo(1));
			Assert.That(second.GetOrCreateMarkerCount, Is.EqualTo(1));
			Assert.That(first.CreatedMarkers["X"].BeginLightweightCount, Is.EqualTo(1));
			Assert.That(second.CreatedMarkers["X"].BeginLightweightCount, Is.EqualTo(1));
		}

		[Test]
		public void Initialize_RejectsNullSession()
		{
			Assert.Throws<ArgumentNullException>(
				() => DeepProfileWeaverRuntime.Initialize(null));
		}

		[Test]
		public void DisposeScope_ByReference_DisposesTheInnerScope()
		{
			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(session);

			var scope = DeepProfileWeaverRuntime.Begin("ByRef.Method");
			var marker = session.CreatedMarkers["ByRef.Method"];
			DeepProfileWeaverRuntime.DisposeScope(ref scope);

			Assert.That(marker.Scopes[0].DisposeCount, Is.EqualTo(1));
		}

		[Test]
		public void Scope_Dispose_PassesThroughToTheInnerScopeEveryTime()
		{
			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(session);

			var scope = DeepProfileWeaverRuntime.Begin("Twice.Method");
			var marker = session.CreatedMarkers["Twice.Method"];
			scope.Dispose();
			scope.Dispose();

			// Carried behavior (recorded, not changed): the struct forwards every
			// dispose to the inner scope; idempotency is the inner scope's contract.
			Assert.That(marker.Scopes[0].DisposeCount, Is.EqualTo(2));
		}

		[Test]
		public void Scope_Default_IsSafeToDisposeRepeatedly()
		{
			var scope = default(DeepProfileWeaverRuntime.Scope);
			Assert.DoesNotThrow(() =>
			{
				scope.Dispose();
				scope.Dispose();
			});
		}
	}
}