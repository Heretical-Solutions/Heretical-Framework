namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Concrete live-stats implementation. Updated by <see cref="ParticleSystemInstance"/>
	/// each step. Plain data, no locking (the owning instance is single-threaded).
	/// </summary>
	public sealed class ParticleSystemStats : IParticleSystemStats
	{
		public int AliveCount { get; set; }

		public int SpawnedThisTick { get; set; }

		public int KilledThisTick { get; set; }

		public int PoolCapacity { get; set; }

		public long PoolBytes { get; set; }

		public long TicksSimulated { get; set; }

		public long LastTickMicros { get; set; }

		public int DroppedOnOverflow { get; set; }
	}
}
