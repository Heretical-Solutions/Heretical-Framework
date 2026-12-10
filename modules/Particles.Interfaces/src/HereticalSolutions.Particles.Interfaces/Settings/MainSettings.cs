using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// The always-on main module: duration, looping, spawn-time properties, gravity,
	/// simulation space, capacity, seed, and fixed-step rate.
	/// </summary>
	[Serializable]
	public struct MainSettings
	{
		/// <summary>Length of one emission cycle in seconds.</summary>
		public float Duration;

		/// <summary>Whether emission restarts each Duration cycle.</summary>
		public bool Looping;

		/// <summary>Simulate as if the system had already run for one Duration on Play.</summary>
		public bool Prewarm;

		public MinMaxCurve StartLifetime;
		public MinMaxCurve StartSpeed;
		public MinMaxCurve StartSize;
		public MinMaxCurve StartRotation;
		public MinMaxGradient StartColor;

		/// <summary>
		/// HDR intensity multiplier applied to the start color at spawn (values &gt; 1 push
		/// particles into HDR range to drive bloom). Multiplies the RGB of the evaluated
		/// start color; alpha is unchanged.
		/// </summary>
		public float StartColorIntensity;

		/// <summary>Multiplier on gravity (units/sec^2 downward), applied to velocity.</summary>
		public MinMaxCurve GravityModifier;

		/// <summary>Local or world simulation/storage space.</summary>
		public ParticleSimulationSpace SimulationSpace;

		/// <summary>Hard cap on simultaneously-alive particles (pool capacity).</summary>
		public int MaxParticles;

		/// <summary>Seed for the deterministic RNG. Same seed + same fixed step ⇒ identical sim.</summary>
		public uint RandomSeed;

		/// <summary>Fixed simulation step rate in Hz (determinism contract).</summary>
		public int FixedStepHz;

		/// <summary>Off-screen behavior (bounds-vs-frustum culling). Host-applied.</summary>
		public ParticleCullingMode CullingMode;

		/// <summary>
		/// Opt-in: run per-particle updaters across worker threads via Parallel.For over
		/// index partitions. Updaters mutate distinct particles (no shared mutable state),
		/// so this is safe and deterministic-per-partition (per-particle results are
		/// identical regardless of thread count). Off by default; beneficial at high
		/// particle counts. Note: with parallel updaters the per-step RNG consumption order
		/// for emission still runs single-threaded, preserving determinism.
		/// </summary>
		public bool ParallelUpdaters;

		/// <summary>Emitter world position (used when SimulationSpace = World).</summary>
		public System.Numerics.Vector3 EmitterPosition;

		/// <summary>Uniform scale applied to shape sampling.</summary>
		public float EmitterScale;

		public static MainSettings Default
		{
			get
			{
				return new MainSettings
				{
					Duration = 5f,
					Looping = true,
					Prewarm = false,
					StartLifetime = MinMaxCurve.FromConstant(5f),
					StartSpeed = MinMaxCurve.FromConstant(5f),
					StartSize = MinMaxCurve.FromConstant(1f),
					StartRotation = MinMaxCurve.FromConstant(0f),
					StartColor = MinMaxGradient.White(),
					StartColorIntensity = 1f,
					GravityModifier = MinMaxCurve.FromConstant(0f),
					SimulationSpace = ParticleSimulationSpace.Local,
					MaxParticles = 1000,
					RandomSeed = 0u,
					FixedStepHz = 60,
					CullingMode = ParticleCullingMode.AlwaysSimulate,
					EmitterPosition = System.Numerics.Vector3.Zero,
					EmitterScale = 1f,
				};
			}
		}
	}
}
