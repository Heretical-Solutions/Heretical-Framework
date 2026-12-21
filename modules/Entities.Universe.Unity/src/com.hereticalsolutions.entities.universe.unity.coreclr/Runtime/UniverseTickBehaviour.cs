using System;

using UnityEngine;

using HereticalSolutions.Entities.Multiworld;

namespace HereticalSolutions.Entities.Universe.Unity
{
	/// <summary>
	/// Host-side tick driver of the entity universe: advances the universe's
	/// scheduled ticks from the Unity update loop at a fixed rate with a bounded
	/// catch-up budget. One driver tick is exactly one universe tick — the
	/// universe's own declared tick phases (the tick-aligned structural command
	/// drain, the structural operation pass, and the scheduled operations of the
	/// declared tick) run in the universe's declared sequential order; the driver
	/// composes that lifecycle and never parallelizes or reorders it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Wiring is explicit composition (no service locators): <see cref="Attach"/>
	/// once with a <see cref="UniverseHost"/>. <see cref="Update"/> drives
	/// <see cref="RunFrame"/> with the engine's delta time; <see cref="RunFrame"/>
	/// is also callable directly for deterministic hosting (headless loops,
	/// EditMode tests, custom update paths) — driving both paths at once
	/// double-advances the simulation, so use one. Disabling the component pauses
	/// the driver and resets the accumulated time: time spent disabled is not
	/// simulated, and re-enabling resumes from the current tick without chasing
	/// it.
	/// </para>
	/// <para>
	/// Overload policy (bounded catch-up): a frame runs at most
	/// <see cref="MaxCatchUpTicksPerFrame"/> universe ticks; accumulated time
	/// beyond that budget is dropped (the accumulator resets). Under sustained
	/// overload the simulation degrades in speed — the universe tick number falls
	/// behind wall-clock time — instead of stalling the frame. Scheduled operations
	/// of dropped ticks never run; queued structural commands stay queued in the
	/// universe until a later drain (they are not lost). A non-positive tick rate
	/// simply does not tick.
	/// </para>
	/// </remarks>
	[AddComponentMenu("HereticalSolutions/Entities Universe/Universe Tick")]
	public sealed class UniverseTickBehaviour : MonoBehaviour
	{
		[SerializeField]
		[Tooltip("Universe ticks per second. Applied per frame; a non-positive rate simply does not tick.")]
		private float ticksPerSecond = 30f;

		[SerializeField]
		[Tooltip("Maximum universe ticks one frame may run (bounded catch-up). Excess accumulated time is dropped.")]
		private int maxCatchUpTicksPerFrame = 4;

		private UniverseHost host;

		private uint currentTick;

		private float accumulator;

		/// <summary>The attached host (null until attached).</summary>
		public UniverseHost Host => host;

		/// <summary>
		/// The last executed universe tick. 0 means no tick executed yet; the
		/// first executed tick is 1.
		/// </summary>
		public uint CurrentTick => currentTick;

		/// <summary>
		/// Universe ticks per second (serialized; applied per frame).
		/// </summary>
		public float TicksPerSecond
		{
			get => ticksPerSecond;
			set => ticksPerSecond = value;
		}

		/// <summary>
		/// Maximum universe ticks one frame may run (serialized; applied per
		/// frame). The bounded catch-up budget.
		/// </summary>
		public int MaxCatchUpTicksPerFrame
		{
			get => maxCatchUpTicksPerFrame;
			set => maxCatchUpTicksPerFrame = value;
		}

		/// <summary>
		/// Fires after each executed universe tick with the tick number and the
		/// tick's completion (false when the universe reported a failed tick —
		/// e.g. an isolated scheduled-operation failure). Dropped (never-run)
		/// ticks do not fire.
		/// </summary>
		public event Action<uint, bool> TickExecuted;

		/// <summary>
		/// Attaches the driver to a host. Throws on a null host, on a host
		/// already attached to a different host (detach first), or on a disposed
		/// host. Re-attaching the same host is idempotent.
		/// </summary>
		public void Attach(UniverseHost host)
		{
			if (host == null)
				throw new ArgumentNullException(nameof(host));

			if (this.host != null && !ReferenceEquals(this.host, host))
				throw new InvalidOperationException(
					"The driver is already attached to a different host; detach first.");

			if (host.IsDisposed)
				throw new InvalidOperationException("The universe host is disposed.");

			this.host = host;
		}

		/// <summary>
		/// Detaches the driver (idempotent). The tick counter is kept — a later
		/// attach continues from the current tick.
		/// </summary>
		public void Detach()
		{
			host = null;
		}

		/// <summary>
		/// Advances the driver by <paramref name="deltaTime"/> seconds: runs up
		/// to <see cref="MaxCatchUpTicksPerFrame"/> universe ticks for the
		/// accumulated time, fires <see cref="TickExecuted"/> per executed tick,
		/// and applies the documented drop policy. Called automatically from
		/// <see cref="Update"/> while the component is enabled; callable directly
		/// for deterministic hosting. A non-positive or NaN delta time is inert.
		/// </summary>
		public void RunFrame(float deltaTime)
		{
			if (host == null || host.IsDisposed)
				return;

			if (deltaTime <= 0f || float.IsNaN(deltaTime))
				return;

			accumulator += deltaTime;

			float interval = ticksPerSecond > 0f
				? 1f / ticksPerSecond
				: float.PositiveInfinity;

			int ticksRun = 0;

			while (accumulator >= interval && ticksRun < maxCatchUpTicksPerFrame)
			{
				uint tick = currentTick + 1;
				bool completed = host.Universe.TryRunScheduledTick(tick);
				currentTick = tick;
				ticksRun++;
				accumulator -= interval;
				TickExecuted?.Invoke(tick, completed);
			}

			if (accumulator >= interval)
				accumulator = 0f;
		}

		private void Update()
		{
			RunFrame(Time.deltaTime);
		}

		private void OnDisable()
		{
			accumulator = 0f;
		}
	}
}