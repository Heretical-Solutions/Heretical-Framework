using System;
using System.Collections.Generic;

namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// A named, reusable timing marker. Obtain instances from
	/// <see cref="IProfilerSession.GetOrCreateMarker"/> and call
	/// <see cref="Begin"/> to start a timed scope. Aggregate statistics are
	/// accumulated across all scopes and can be read at any time without
	/// disturbing ongoing measurement.
	/// </summary>
	/// <remarks>
	/// Implementations are thread-safe: the same marker may be used from
	/// multiple threads concurrently. Per-thread data is isolated and merged
	/// into the aggregate properties.
	/// </remarks>
	public interface IProfilingMarker
		: IDisposable
	{
		/// <summary>
		/// Human-readable marker name (e.g. <c>"Physics.Simulate"</c>).
		/// Unique within the owning session.
		/// </summary>
		string Name { get; }

		/// <summary>
		/// Optional category for filtering (e.g. <c>"Physics"</c>, <c>"AI"</c>).
		/// Empty string when uncategorized.
		/// </summary>
		string Category { get; }

		/// <summary>
		/// Begins a timed scope. Returns a lightweight struct scope that ends
		/// timing when disposed. Safe to call from any thread.
		/// </summary>
		/// <returns>A scope that ends timing on <see cref="IDisposable.Dispose"/>.</returns>
		IProfilingScope Begin();

		/// <summary>
		/// Begins a high-frequency scope intended for machine-generated
		/// instrumentation such as IL-woven ranges.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The backends receive the begin and end events with correct timing,
		/// so the range appears in Tracy.
		/// </para>
		/// <para>
		/// The originally documented design — skipping the per-scope allocation
		/// measurement and the per-marker counter accumulation — is NOT
		/// implemented by the carried implementation: lightweight scopes share
		/// the full recording path of <see cref="Begin"/>, so the per-marker
		/// counters accumulate, and the allocation figure recorded per scope is
		/// the calling thread's cumulative
		/// <see cref="GC.GetAllocatedBytesForCurrentThread"/> value at scope
		/// end (the scope starts from 0, not from the value at begin), not a
		/// per-scope delta. Characterization tests pin this behavior; a true
		/// skip or a proper per-scope measurement remains a deferred
		/// implementation decision.
		/// </para>
		/// </remarks>
		/// <returns>A scope that ends timing on <see cref="IDisposable.Dispose"/>.</returns>
		IProfilingScope BeginLightweight();

		/// <summary>
		/// Begins a timed scope and returns it as the unboxed
		/// <see cref="ProfilingScope"/> struct, avoiding the heap boxing that
		/// the <see cref="IProfilingScope"/> return path of <see cref="Begin"/>
		/// incurs on every call.
		/// </summary>
		/// <remarks>
		/// Owner-approved batch-6 remediation (2026-12-17): the
		/// interface-returning <see cref="Begin"/> boxes the scope struct on
		/// every call (40 bytes/call measured on x64 .NET 10, even when
		/// profiling is disabled). This overload returns the struct by value
		/// and records identical data without boxing. Additive — the existing
		/// <see cref="Begin"/> is unchanged for callers that prefer the
		/// interface.
		/// </remarks>
		/// <returns>
		/// The unboxed scope that ends timing on
		/// <see cref="IDisposable.Dispose"/>.
		/// </returns>
		ProfilingScope BeginUnboxed();

		/// <summary>
		/// Begins a high-frequency scope as the unboxed <see cref="ProfilingScope"/>
		/// struct, avoiding the heap boxing of the <see cref="IProfilingScope"/>
		/// return path of <see cref="BeginLightweight"/>. See
		/// <see cref="BeginUnboxed"/> for the boxing rationale.
		/// </summary>
		/// <returns>
		/// The unboxed scope that ends timing on
		/// <see cref="IDisposable.Dispose"/>.
		/// </returns>
		ProfilingScope BeginLightweightUnboxed();

		/// <summary>
		/// Total accumulated time across all scopes, in milliseconds.
		/// </summary>
		double TotalElapsedMs { get; }

		/// <summary>
		/// Total number of completed scopes.
		/// </summary>
		long TotalCalls { get; }

		/// <summary>
		/// Elapsed time accumulated during the current frame, in milliseconds.
		/// Reset when the owning session ends a frame.
		/// </summary>
		double CurrentFrameElapsedMs { get; }

		/// <summary>
		/// Number of completed scopes during the current frame.
		/// </summary>
		long CurrentFrameCalls { get; }

		/// <summary>
		/// Elapsed time from the last completed frame, in milliseconds.
		/// </summary>
		double LastFrameElapsedMs { get; }

		/// <summary>
		/// Number of completed scopes in the last completed frame.
		/// </summary>
		long LastFrameCalls { get; }

		/// <summary>
		/// Total bytes allocated on the GC heap across all scopes on the
		/// calling thread, measured via
		/// <see cref="GC.GetAllocatedBytesForCurrentThread"/>.
		/// </summary>
		long TotalAllocatedBytes { get; }

		/// <summary>
		/// GC bytes allocated during the current frame.
		/// </summary>
		long CurrentFrameAllocatedBytes { get; }

		/// <summary>
		/// GC bytes allocated during the last completed frame.
		/// </summary>
		long LastFrameAllocatedBytes { get; }
	}
}
