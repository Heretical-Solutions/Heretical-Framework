using System;
using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Deterministic simulated async <see cref="ICellContentLoader"/> over
	/// <see cref="FakeCellContentLoader"/> (Stage 7, spec §4.5): a load
	/// completes only after the handle has survived
	/// <see cref="DefaultPassesToComplete"/> explicit pumps (or an optional
	/// per-cell latency override) — the handle walks
	/// Queued → Loading → Ready/Failed/Cancelled across multiple passes
	/// instead of completing synchronously inside BeginLoad.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This loader exists to prove the async machinery: in-flight budgets,
	/// multi-pass completion polling, mid-flight cancellation safety, and
	/// handle/reservation release accounting. It is deliberately
	/// pump-driven (no threads, no clock) so tests are deterministic; the
	/// handle shape mirrors the AP3 <c>IAsyncAssetRef</c> pattern, where a
	/// host-ticked completion pump turns background work into main-thread
	/// completions (amendment 08: the real worker-thread backends land with
	/// Stage 8, the orchestration logic is developed against fakes).
	/// </para>
	/// <para>
	/// Cancellation and release are delegated to the inner fake and stay
	/// idempotent in every state. Assets are acquired only when the load
	/// actually completes (a cancelled in-flight load never acquires).
	/// </para>
	/// </remarks>
	public sealed class SimulatedAsyncCellLoader : ICellContentLoader
	{
		private sealed class PendingEntry
		{
			public IStreamingHandle Handle;

			public int PassesRemaining;
		}

		private readonly FakeCellContentLoader inner;

		private readonly List<PendingEntry> pending = new List<PendingEntry>();

		private readonly Dictionary<int, int> passesToCompleteByCell =
			new Dictionary<int, int>();

		public SimulatedAsyncCellLoader(
			FakeCellContentLoader inner = null,
			int defaultPassesToComplete = 1)
		{
			this.inner = inner ?? new FakeCellContentLoader();

			// Async simulation REQUIRES manual completion: handles complete
			// only through Advance(), never synchronously inside BeginLoad.
			this.inner.CompletionMode = FakeLoaderCompletionMode.Manual;

			if (defaultPassesToComplete < 1)
				defaultPassesToComplete = 1;

			DefaultPassesToComplete = defaultPassesToComplete;
		}

		/// <summary>
		/// How many pumps a load takes by default (minimum 1 — a pump
		/// issued the pass after BeginLoad completes the handle).
		/// </summary>
		public int DefaultPassesToComplete { get; }

		/// <summary>
		/// Total pumps issued through <see cref="Advance"/> (async passes
		/// simulated).
		/// </summary>
		public int PumpCount { get; private set; }

		/// <summary>
		/// Total handles that reached Ready through this loader.
		/// </summary>
		public int Completed { get; private set; }

		/// <summary>The inner fake (asset accounting, failure injection).</summary>
		public FakeCellContentLoader Inner => inner;

		/// <summary>Handles currently in flight (not yet completed).</summary>
		public int InFlightCount => pending.Count;

		/// <summary>
		/// Overrides the latency for one cell's next loads.
		/// </summary>
		public void SetPassesToComplete(StreamingCellId cell, int passes)
		{
			if (passes < 1)
				passes = 1;

			passesToCompleteByCell[cell.Ordinal] = passes;
		}

		/// <inheritdoc/>
		public IStreamingHandle BeginLoad(in StreamingCellDescriptor cell, LoadPriority priority)
		{
			IStreamingHandle handle = inner.BeginLoad(in cell, priority);

			int passes =
				passesToCompleteByCell.TryGetValue(cell.Id.Ordinal, out int overridePasses)
					? overridePasses
					: DefaultPassesToComplete;

			pending.Add(new PendingEntry
			{
				Handle = handle,
				PassesRemaining = passes,
			});

			return handle;
		}

		/// <summary>
		/// Advances the simulation by one pass: every in-flight handle's
		/// remaining latency ticks down; handles reaching zero complete
		/// (or fail when the cell was marked via
		/// <see cref="FakeCellContentLoader.FailNextLoadFor"/>). Call
		/// exactly once per scheduler pass for a stable N-passes latency.
		/// </summary>
		public void Advance()
		{
			PumpCount++;

			for (int i = 0; i < pending.Count; i++)
			{
				PendingEntry entry = pending[i];

				LoadState state = entry.Handle.State;

				if (state != LoadState.Queued && state != LoadState.Loading)
					continue;

				entry.PassesRemaining--;

				if (entry.PassesRemaining > 0)
					continue;

				// Per-handle completion: only the elapsed handle finishes —
				// CompleteAll would flush every latency still in flight.
				inner.Complete(entry.Handle);

				if (entry.Handle.State == LoadState.Ready)
					Completed++;
			}

			for (int i = pending.Count - 1; i >= 0; i--)
			{
				LoadState state = pending[i].Handle.State;

				if (state != LoadState.Queued && state != LoadState.Loading)
					pending.RemoveAt(i);
			}
		}

		/// <inheritdoc/>
		public void Cancel(IStreamingHandle handle)
		{
			inner.Cancel(handle);

			// A cancelled handle leaves the in-flight list immediately —
			// it can never complete, so its latency is moot.
			for (int i = pending.Count - 1; i >= 0; i--)
			{
				if (ReferenceEquals(pending[i].Handle, handle))
					pending.RemoveAt(i);
			}
		}

		/// <inheritdoc/>
		public void Release(IStreamingHandle handle)
		{
			inner.Release(handle);
		}
	}
}
