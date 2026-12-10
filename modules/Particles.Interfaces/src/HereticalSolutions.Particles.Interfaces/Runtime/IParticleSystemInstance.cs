using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A live, transport-controllable particle system instance. One instance = one
	/// playing (or paused) effect. Host pumps <see cref="Tick"/> from its Update and
	/// <see cref="EmitRenderCommands"/> from its Render. Fully instance-scoped:
	/// no mutable statics, no hidden threads.
	/// </summary>
	public interface IParticleSystemInstance : IDisposable
	{
		/// <summary>Current playback state.</summary>
		ParticlePlaybackState State { get; }

		/// <summary>
		/// Where the simulation executes (CPU or GPU). See GPU_COMPUTE_DESIGN.md.
		/// </summary>
		ParticleExecutionMode ExecutionMode { get; }

		/// <summary>
		/// Whether <see cref="Rewind"/> reproduces state exactly (deterministic replay).
		/// True on the CPU path; false on the GPU path (GPU Rewind falls back to
		/// stop-and-restart, which is not a bit-exact replay).
		/// </summary>
		bool SupportsDeterministicRewind { get; }

		/// <summary>Simulated time in seconds (fixed-step clock).</summary>
		float Time { get; }

		/// <summary>True while playing or while any particles are still alive.</summary>
		bool IsAlive { get; }

		/// <summary>Live telemetry.</summary>
		IParticleSystemStats Stats { get; }

		/// <summary>Current world-space bounds of alive particles (recomputed each step).</summary>
		ParticleBounds Bounds { get; }

		/// <summary>Read-only view of the live particle buffer (valid until next Tick).</summary>
		IParticleBufferView Buffer { get; }

		/// <summary>
		/// Mesh source resolver for <see cref="ParticleRenderMode.Mesh"/>. Set by the host
		/// driver (e.g. the Unity mesh registry). Null when no mesh provider is available.
		/// </summary>
		IParticleMeshProvider MeshProvider { get; set; }

		/// <summary>
		/// Live sub-emitter child instances (empty when the SubEmitters module is off).
		/// Hosts render these alongside the parent. Read-only; do not hold across a rebuild.
		/// </summary>
		System.Collections.Generic.IReadOnlyList<IParticleSystemInstance> SubEmitterChildren { get; }

		/// <summary>Begin (or restart) emission.</summary>
		void Play();

		/// <summary>Freeze simulation; Tick accumulates no time.</summary>
		void Pause();

		/// <summary>
		/// Update the emitter's world transform. Hosts call this every frame from their
		/// transform so moving/rotating/scaling the emitter is reflected in simulation and
		/// rendering.
		/// </summary>
		void SetEmitterTransform(in ParticleEmitterTransform transform);

		/// <summary>The emitter transform currently used by the simulation.</summary>
		ParticleEmitterTransform CurrentEmitterTransform { get; }

		/// <summary>
		/// Playback speed multiplier applied to the delta time fed into <see cref="Tick"/>.
		/// Default 1.0. Values &gt; 1 fast-forward, &lt; 1 slow-motion. Note: a non-1 time
		/// scale makes wall-clock time diverge from simulated time, which affects rewind
		/// parity (rewind replays simulated time, not wall-clock).
		/// </summary>
		float TimeScale { get; set; }

		/// <summary>Fired when playback starts (Play).</summary>
		event System.Action OnStarted;

		/// <summary>Fired when playback stops (Stop).</summary>
		event System.Action OnStopped;

		/// <summary>Fired each tick in which particles died, with the count that died.</summary>
		event System.Action<int> OnParticlesDied;

		/// <summary>Fired when a spawn was dropped because the pool was full.</summary>
		event System.Action OnPoolExhausted;

		/// <summary>
		/// Apply new settings. Non-structural value changes are hot-applied in place with no
		/// rebuild (they take effect next tick). Returns true when the change is structural
		/// (module toggle, capacity, simulation space, seed) and the instance must be rebuilt.
		/// </summary>
		bool ApplyHotSettings(ParticleSystemSettings newSettings);

		/// <summary>Stop emitting. If <paramref name="clearParticles"/>, also kill live particles.</summary>
		void Stop(bool clearParticles);

		/// <summary>
		/// Reset to the seed and deterministically re-simulate to <paramref name="toTime"/>
		/// using the fixed step. Exact only under the fixed-step + seeded-RNG contract.
		/// </summary>
		void Rewind(float toTime = 0f);

		/// <summary>Headless fast-forward to a time using a fixed step (editor preview / tests).</summary>
		void Simulate(float toTime, float fixedStep);

		/// <summary>Advance the simulation by real elapsed time (fixed-step accumulator inside).</summary>
		void Tick(float deltaTime);

		/// <summary>
		/// Emit buffer-upload + draw commands for this frame into the driver sink.
		/// </summary>
		void EmitRenderCommands(in ParticleRenderContext ctx, IParticleRenderCommandBuffer sink);
	}
}
