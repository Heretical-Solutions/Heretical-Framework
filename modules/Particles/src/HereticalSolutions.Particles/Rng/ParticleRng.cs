namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Deterministic xorshift128+ pseudo-random number generator. Two <see cref="ulong"/>
	/// of state, fully snapshot-able via <see cref="GetState"/>/<see cref="SetState"/>.
	/// Same seed + same call sequence ⇒ identical output — this is the contract that
	/// Rewind (deterministic re-simulation) is built on.
	///
	/// Self-contained (no framework dependency) per the Stage-0 pinned decision.
	/// Not cryptographically secure; suitable for simulation only.
	/// </summary>
	public struct ParticleRng
	{
		private ulong s0;
		private ulong s1;

		public ParticleRng(uint seed)
		{
			// SplitMix-style expansion so seed=0 and adjacent seeds diverge strongly.
			s0 = SplitMix64(seed);
			s1 = SplitMix64(seed ^ 0x9E3779B9u);
			if (s0 == 0 && s1 == 0)
				s1 = 0x2545F4914F6CDD1DUL;
		}

		private ParticleRng(ulong state0, ulong state1)
		{
			s0 = state0;
			s1 = state1;
		}

		private static ulong SplitMix64(ulong x)
		{
			x += 0x9E3779B97F4A7C15UL;
			x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
			x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
			return x ^ (x >> 31);
		}

		/// <summary>Snapshot the internal state (for save/restore).</summary>
		public void GetState(out ulong state0, out ulong state1)
		{
			state0 = s0;
			state1 = s1;
		}

		/// <summary>Restore a previously snapshotted state.</summary>
		public void SetState(ulong state0, ulong state1)
		{
			s0 = state0;
			s1 = state1;
			if (s0 == 0 && s1 == 0)
				s1 = 0x2545F4914F6CDD1DUL;
		}

		/// <summary>Advance and return the next 64-bit value.</summary>
		public ulong NextUInt64()
		{
			ulong x = s0;
			ulong y = s1;
			s0 = y;
			x ^= x << 23;
			s1 = x ^ y ^ (x >> 17) ^ (y >> 26);
			return s1 + y;
		}

		/// <summary>Next float in [0, 1).</summary>
		public float NextFloat()
		{
			// Take the top 24 bits for a uniform [0,1) float.
			return (NextUInt64() >> 40) * (1.0f / 16777216.0f);
		}

		/// <summary>Next float in [min, max).</summary>
		public float NextFloat(float min, float max)
		{
			return min + NextFloat() * (max - min);
		}

		/// <summary>Next int in [min, max).</summary>
		public int NextInt(int min, int max)
		{
			if (max <= min)
				return min;
			ulong range = (ulong)(max - min);
			return min + (int)(NextUInt64() % range);
		}

		/// <summary>Clone this generator in its current state.</summary>
		public ParticleRng Clone()
		{
			return new ParticleRng(s0, s1);
		}
	}
}
