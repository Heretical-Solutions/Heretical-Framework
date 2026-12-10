namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Live, queryable telemetry for a particle system instance. Cheap to keep
	/// and invaluable when debugging.
	/// </summary>
	public interface IParticleSystemStats
	{
		/// <summary>Currently-alive particle count.</summary>
		int AliveCount { get; }

		/// <summary>Particles spawned during the last Tick.</summary>
		int SpawnedThisTick { get; }

		/// <summary>Particles killed during the last Tick.</summary>
		int KilledThisTick { get; }

		/// <summary>Pool capacity (MaxParticles) in particles.</summary>
		int PoolCapacity { get; }

		/// <summary>Pool memory footprint in bytes (capacity × stride).</summary>
		long PoolBytes { get; }

		/// <summary>Total fixed simulation steps executed since Play.</summary>
		long TicksSimulated { get; }

		/// <summary>Wall-clock microseconds spent in the last Tick (best-effort).</summary>
		long LastTickMicros { get; }

		/// <summary>Particles dropped on spawn because the pool was full (last Tick).</summary>
		int DroppedOnOverflow { get; }
	}
}
