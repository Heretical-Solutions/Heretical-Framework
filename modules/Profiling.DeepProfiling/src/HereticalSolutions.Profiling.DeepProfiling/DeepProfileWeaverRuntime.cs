using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace HereticalSolutions.Profiling.DeepProfiling
{
	/// <summary>
	/// Runtime entry points that the IL weaver inserts into method bodies.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This is the weaving counterpart to the <c>[DeepProfile]</c> source
	/// generator. Instead of requiring you to mark and restructure individual
	/// methods, the weaver rewrites every eligible method body in the target
	/// assemblies at compile time so each one emits a profiling range.
	/// </para>
	/// <para>
	/// The generated call shape is a struct scope, which keeps the hot path
	/// allocation-free and avoids boxing the <see cref="IProfilingScope"/>:
	/// </para>
	/// <code>
	/// DeepProfileWeaverRuntime.Scope __dp = DeepProfileWeaverRuntime.Begin("Ns.Type.Method");
	/// try { /* original body, rewritten returns */ }
	/// finally { __dp.Dispose(); }
	/// </code>
	/// <para>
	/// Every method reports through the same session as the rest of the Profiling framework,
	/// so woven ranges land on the same Tracy thread row as hand-written markers.
	/// </para>
	/// <para>
	/// When no session is attached, or profiling is disabled, <see cref="Begin(string)"/>
	/// returns a default <see cref="Scope"/> whose <see cref="Scope.Dispose"/> is
	/// a no-op. In that state the only cost per method is one static null check.
	/// </para>
	/// </remarks>
	public static class DeepProfileWeaverRuntime
	{
		private static IProfilerSession session;

		/// <summary>
		/// Whether the weaver runtime has a session and should emit ranges.
		/// Checked once per entry on the hot path, so it is kept as a single
		/// field read.
		/// </summary>
		public static bool Enabled { get; private set; }

		/// <summary>
		/// Attaches the session used by woven methods. Called once at startup by
		/// <c>ProfilingBootstrap</c>.
		/// </summary>
		public static void Initialize(
			IProfilerSession profilerSession)
		{
			session = profilerSession
				?? throw new ArgumentNullException(nameof(profilerSession));

			// Cached markers belong to the previous session, if any.
			ClearMarkerCache();

			Enabled = true;
		}

		/// <summary>
		/// Detaches the session so woven methods become no-ops. Used when
		/// profiling is toggled off at runtime.
		/// </summary>
		public static void Shutdown()
		{
			Enabled = false;

			ClearMarkerCache();

			session = null;
		}

		/// <summary>
		/// Refreshes <see cref="Enabled"/> from the session's own flag so a
		/// runtime toggle takes effect without re-weaving.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void RefreshEnabledState()
		{
			Enabled = session != null && session.IsEnabled;
		}

		/// <summary>
		/// Opens a range for the current method. This is the method the weaver
		/// calls on entry; it is not intended for manual use.
		/// </summary>
		/// <param name="name">
		/// Fully qualified method name baked in by the weaver at compile time.
		/// </param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static Scope Begin(
			string name)
		{
			if (!Enabled)
				return default;

			var localSession = session;

			if (localSession == null || !localSession.IsEnabled)
				return default;

			var marker = GetCachedMarker(localSession, name);

			return marker == null
				? default
				: new Scope(marker.BeginLightweight());
		}

		/// <summary>
		/// Opens a range with an explicit category. Used when the weaver has a
		/// namespace-derived category to attach.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static Scope Begin(
			string name,
			string category)
		{
			if (!Enabled)
				return default;

			var localSession = session;

			if (localSession == null || !localSession.IsEnabled)
				return default;

			var marker = GetCachedMarker(localSession, name);

			return marker == null
				? default
				: new Scope(marker.BeginLightweight());
		}

		/// <summary>
		/// Per-thread marker cache keyed by method name.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Weaving puts a range on every method, so the session's marker lookup,
		/// which takes a lock and walks a dictionary, would be paid thousands of
		/// times per frame. This cache removes that cost from the hot path: after
		/// the first call for a given name, opening a range is one dictionary
		/// read.
		/// </para>
		/// <para>
		/// It is per-thread so two threads never contend on the same dictionary,
		/// and because a marker is a stateless handle the duplication is
		/// harmless.
		/// </para>
		/// </remarks>
		[ThreadStatic]
		private static Dictionary<string, IProfilingMarker> markerCache;

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static IProfilingMarker GetCachedMarker(
			IProfilerSession localSession,
			string name)
		{
			var cache = markerCache;

			if (cache == null)
			{
				cache = new Dictionary<string, IProfilingMarker>(
					256,
					StringComparer.Ordinal);

				markerCache = cache;
			}

			if (cache.TryGetValue(name, out var cached))
				return cached;

			var marker = localSession.GetOrCreateMarker(name, string.Empty);

			if (marker != null)
				cache[name] = marker;

			return marker;
		}

		/// <summary>
		/// Clears the per-thread marker cache. Call when the session is swapped,
		/// because cached markers belong to the previous session.
		/// </summary>
		public static void ClearMarkerCache()
		{
			markerCache?.Clear();
		}

		/// <summary>
		/// A disposable profiling range. A struct so the hot path does not
		/// allocate; disposing twice is safe.
		/// </summary>
		/// <remarks>
		/// Woven code disposes the scope through <see cref="DisposeScope(ref Scope)"/>
		/// rather than an instance <c>Dispose</c>. Taking the scope by reference
		/// keeps the value off the evaluation stack in the exception handler,
		/// which avoids an IL-level hazard: a struct that spans a protected
		/// region has to be sized correctly for the JIT, and Cecil's stack
		/// accounting does not model that reliably.
		/// </remarks>
		public readonly struct Scope
			: IDisposable
		{
			private readonly IProfilingScope inner;

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			internal Scope(
				IProfilingScope inner)
			{
				this.inner = inner;
			}

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			public void Dispose()
			{
				inner?.Dispose();
			}
		}

		/// <summary>
		/// Disposes a scope held in a local. This is the entry point the weaver
		/// calls from the finally handler.
		/// </summary>
		/// <param name="scope">The scope local, passed by reference.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void DisposeScope(
			ref Scope scope)
		{
			scope.Dispose();
		}
	}
}
