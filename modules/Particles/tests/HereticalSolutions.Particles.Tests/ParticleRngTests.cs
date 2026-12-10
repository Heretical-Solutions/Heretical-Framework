using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	[TestFixture]
	public class ParticleRngTests
	{
		[Test]
		public void SameSeed_ProducesIdenticalSequence()
		{
			var a = new ParticleRng(42u);
			var b = new ParticleRng(42u);

			for (int i = 0; i < 100; i++)
			{
				Assert.That(a.NextFloat(), Is.EqualTo(b.NextFloat()),
					$"Divergence at step {i}");
			}
		}

		[Test]
		public void DifferentSeeds_ProduceDifferentSequences()
		{
			var a = new ParticleRng(1u);
			var b = new ParticleRng(2u);

			bool anyDifferent = false;
			for (int i = 0; i < 10; i++)
			{
				if (a.NextFloat() != b.NextFloat())
				{
					anyDifferent = true;
					break;
				}
			}
			Assert.That(anyDifferent, Is.True, "Different seeds produced identical sequences.");
		}

		[Test]
		public void SnapshotRestore_ContinuesSequenceIdentically()
		{
			var rng = new ParticleRng(7u);

			// Advance partway.
			for (int i = 0; i < 5; i++)
				rng.NextFloat();

			// Snapshot.
			rng.GetState(out ulong s0, out ulong s1);

			// Record the continuation from the snapshot point.
			var reference = new ParticleRng(7u);
			for (int i = 0; i < 5; i++)
				reference.NextFloat();

			// Restore and verify the continuation matches.
			rng.SetState(s0, s1);
			for (int i = 0; i < 20; i++)
			{
				Assert.That(rng.NextFloat(), Is.EqualTo(reference.NextFloat()),
					$"Post-restore divergence at step {i}");
			}
		}

		[Test]
		public void NextFloat_StaysInUnitRange()
		{
			var rng = new ParticleRng(123u);
			for (int i = 0; i < 1000; i++)
			{
				float v = rng.NextFloat();
				Assert.That(v, Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
			}
		}

		[Test]
		public void ZeroSeed_IsValidAndDeterministic()
		{
			var a = new ParticleRng(0u);
			var b = new ParticleRng(0u);
			Assert.That(a.NextFloat(), Is.EqualTo(b.NextFloat()));
		}
	}
}
