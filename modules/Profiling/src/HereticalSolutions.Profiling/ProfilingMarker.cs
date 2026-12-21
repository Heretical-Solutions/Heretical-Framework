using System;
using System.Threading;

namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// Default implementation of <see cref="IProfilingMarker"/>. Thread-safe
	/// via lock-free <see cref="Interlocked"/> operations. All timing uses
	/// <see cref="System.Diagnostics.Stopwatch.GetTimestamp"/> for maximum
	/// resolution and minimum overhead.
	/// </summary>
	internal sealed class ProfilingMarker
		: IProfilingMarker, IProfilingScopeRecorder
	{
		private static readonly double TicksToMsFactor =
			1000.0 / System.Diagnostics.Stopwatch.Frequency;

		private readonly ProfilerSession session;

		// Aggregate counters (all accessed via Interlocked)
		private long totalElapsedTicks;
		private long totalCalls;
		private long currentFrameElapsedTicks;
		private long currentFrameCalls;
		private long lastFrameElapsedTicks;
		private long lastFrameCalls;
		private long totalAllocatedBytes;
		private long currentFrameAllocatedBytes;
		private long lastFrameAllocatedBytes;

		private int disposed;

		internal ProfilingMarker(
			string name,
			string category,
			ProfilerSession session)
		{
			Name = name;
			Category = category ?? string.Empty;
			this.session = session;
		}

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public string Category { get; }

		/// <inheritdoc/>
		public double TotalElapsedMs =>
			Interlocked.Read(ref totalElapsedTicks) * TicksToMsFactor;

		/// <inheritdoc/>
		public long TotalCalls =>
			Interlocked.Read(ref totalCalls);

		/// <inheritdoc/>
		public double CurrentFrameElapsedMs =>
			Interlocked.Read(ref currentFrameElapsedTicks) * TicksToMsFactor;

		/// <inheritdoc/>
		public long CurrentFrameCalls =>
			Interlocked.Read(ref currentFrameCalls);

		/// <inheritdoc/>
		public double LastFrameElapsedMs =>
			Interlocked.Read(ref lastFrameElapsedTicks) * TicksToMsFactor;

		/// <inheritdoc/>
		public long LastFrameCalls =>
			Interlocked.Read(ref lastFrameCalls);

		/// <inheritdoc/>
		public long TotalAllocatedBytes =>
			Interlocked.Read(ref totalAllocatedBytes);

		/// <inheritdoc/>
		public long CurrentFrameAllocatedBytes =>
			Interlocked.Read(ref currentFrameAllocatedBytes);

		/// <inheritdoc/>
		public long LastFrameAllocatedBytes =>
			Interlocked.Read(ref lastFrameAllocatedBytes);

		/// <inheritdoc/>
		public IProfilingScope Begin()
		{
			if (session == null || !session.IsEnabled)
				return default(ProfilingScope);

			session.NotifyMarkerBegin(this);

			return new ProfilingScope(
				this,
				System.Diagnostics.Stopwatch.GetTimestamp(),
				GC.GetAllocatedBytesForCurrentThread());
		}

		/// <summary>
		/// Opens a lightweight scope for high-frequency, machine-generated
		/// instrumentation such as IL-woven ranges.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The backends receive the begin and end events with correct timing, so
		/// the range is visible in Tracy.
		/// </para>
		/// <para>
		/// The originally documented design — skipping the per-scope allocation
		/// measurement and the per-marker counter accumulation (weaving puts a
		/// range on every method, so at that call frequency the measurement and
		/// the interlocked counter updates would cost more than they reveal) —
		/// is NOT implemented by the carried implementation: lightweight scopes
		/// share the full recording path of <see cref="Begin"/>, so the
		/// per-marker counters accumulate, and the allocation figure recorded
		/// per scope is the calling thread's cumulative
		/// <see cref="GC.GetAllocatedBytesForCurrentThread"/> value at scope end
		/// (the scope starts from 0, not from the value at begin), not a
		/// per-scope delta. Characterization tests pin this behavior; a true
		/// skip or a proper per-scope measurement remains a deferred
		/// implementation decision.
		/// </para>
		/// </remarks>
		public IProfilingScope BeginLightweight()
		{
			if (session == null || !session.IsEnabled)
				return default(ProfilingScope);

			session.NotifyMarkerBegin(this);

			return new ProfilingScope(this, System.Diagnostics.Stopwatch.GetTimestamp(), 0L);
		}

		/// <inheritdoc/>
		public ProfilingScope BeginUnboxed()
		{
			if (session == null || !session.IsEnabled)
				return default;

			session.NotifyMarkerBegin(this);

			return new ProfilingScope(
				this,
				System.Diagnostics.Stopwatch.GetTimestamp(),
				GC.GetAllocatedBytesForCurrentThread());
		}

		/// <inheritdoc/>
		public ProfilingScope BeginLightweightUnboxed()
		{
			if (session == null || !session.IsEnabled)
				return default;

			session.NotifyMarkerBegin(this);

			return new ProfilingScope(this, System.Diagnostics.Stopwatch.GetTimestamp(), 0L);
		}

		/// <summary>
		/// Records a completed scope. Called by <see cref="ProfilingScope.Dispose"/>
		/// through the <see cref="IProfilingScopeRecorder"/> seam.
		/// </summary>
		public void RecordScope(
			long elapsedTicks,
			long allocatedBytes)
		{
			Interlocked.Add(ref totalElapsedTicks, elapsedTicks);
			Interlocked.Increment(ref totalCalls);
			Interlocked.Add(ref currentFrameElapsedTicks, elapsedTicks);
			Interlocked.Increment(ref currentFrameCalls);
			Interlocked.Add(ref totalAllocatedBytes, allocatedBytes);
			Interlocked.Add(ref currentFrameAllocatedBytes, allocatedBytes);

			double elapsedMs = elapsedTicks * TicksToMsFactor;

			session?.NotifyMarkerEnd(this, elapsedMs, allocatedBytes);
		}

		/// <summary>
		/// Rotates per-frame counters. Called by the owning session at frame end.
		/// </summary>
		internal void RotateFrame()
		{
			Interlocked.Exchange(
				ref lastFrameElapsedTicks,
				Interlocked.Exchange(ref currentFrameElapsedTicks, 0));

			Interlocked.Exchange(
				ref lastFrameCalls,
				Interlocked.Exchange(ref currentFrameCalls, 0));

			Interlocked.Exchange(
				ref lastFrameAllocatedBytes,
				Interlocked.Exchange(ref currentFrameAllocatedBytes, 0));
		}

		/// <summary>
		/// Resets all counters to zero. The marker remains registered.
		/// </summary>
		internal void Reset()
		{
			Interlocked.Exchange(ref totalElapsedTicks, 0);
			Interlocked.Exchange(ref totalCalls, 0);
			Interlocked.Exchange(ref currentFrameElapsedTicks, 0);
			Interlocked.Exchange(ref currentFrameCalls, 0);
			Interlocked.Exchange(ref lastFrameElapsedTicks, 0);
			Interlocked.Exchange(ref lastFrameCalls, 0);
			Interlocked.Exchange(ref totalAllocatedBytes, 0);
			Interlocked.Exchange(ref currentFrameAllocatedBytes, 0);
			Interlocked.Exchange(ref lastFrameAllocatedBytes, 0);
		}

		/// <summary>
		/// Captures a snapshot of current state.
		/// </summary>
		internal MarkerSnapshot CaptureSnapshot()
		{
			return new MarkerSnapshot
			{
				Name = Name,
				Category = Category,
				TotalElapsedMs = TotalElapsedMs,
				TotalCalls = TotalCalls,
				CurrentFrameElapsedMs = CurrentFrameElapsedMs,
				CurrentFrameCalls = CurrentFrameCalls,
				LastFrameElapsedMs = LastFrameElapsedMs,
				LastFrameCalls = LastFrameCalls,
				TotalAllocatedBytes = TotalAllocatedBytes,
				CurrentFrameAllocatedBytes = CurrentFrameAllocatedBytes,
				LastFrameAllocatedBytes = LastFrameAllocatedBytes,
			};
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (Interlocked.Exchange(ref disposed, 1) == 1)
				return;

			Reset();
		}
	}
}
