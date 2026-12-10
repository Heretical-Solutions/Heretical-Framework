using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	[TestFixture]
	public class ParticlePoolTests
	{
		private static ParticleLayout MakeLayout(params ParticleField[] fields)
		{
			return new ParticleLayout(fields);
		}

		[Test]
		public void Layout_ComputesOffsetsAndStride()
		{
			var layout = MakeLayout(
				ParticleFields.Position,   // Vector3 = 12
				ParticleFields.RandomSeed);// Scalar = 4

			// Position (12) then RandomSeed (4) = 16, padded to 16.
			Assert.That(layout.Stride, Is.EqualTo(16));
			Assert.That(layout.OffsetOf("Position"), Is.EqualTo(0));
			Assert.That(layout.OffsetOf("RandomSeed"), Is.EqualTo(12));
		}

		[Test]
		public void Layout_SortsWidestFirstForAlignment()
		{
			var layout = MakeLayout(
				ParticleFields.RandomSeed, // 4
				ParticleFields.Color,      // 16 (Vector4)
				ParticleFields.Position);  // 12

			// Color (16) should come first, then Position (12), then RandomSeed (4).
			Assert.That(layout.OffsetOf("Color"), Is.EqualTo(0));
			Assert.That(layout.OffsetOf("Position"), Is.EqualTo(16));
			Assert.That(layout.OffsetOf("RandomSeed"), Is.EqualTo(28));
			Assert.That(layout.Stride, Is.EqualTo(32)); // 28 + 4 = 32, padded to 32
		}

		[Test]
		public void Spawn_FillsUntilCapacity_ThenOverflowFails()
		{
			var layout = MakeLayout(ParticleFields.Position);
			using (var pool = new ParticlePool(layout, 4))
			{
				for (int i = 0; i < 4; i++)
				{
					Assert.That(pool.TrySpawn(out _), Is.True, $"spawn {i} should succeed");
				}
				Assert.That(pool.AliveCount, Is.EqualTo(4));
				Assert.That(pool.TrySpawn(out _), Is.False, "overflow spawn should fail");
				Assert.That(pool.AliveCount, Is.EqualTo(4), "failed spawn must not change count");
			}
		}

		[Test]
		public void Kill_SwapBackCompacts_AndPreservesLiveData()
		{
			var layout = MakeLayout(ParticleFields.Position, ParticleFields.RandomSeed);
			using (var pool = new ParticlePool(layout, 8))
			{
				// Spawn 4 particles with distinct seeds.
				for (int i = 0; i < 4; i++)
				{
					pool.TrySpawn(out var h);
					pool.GetScalar(h, ParticleFields.RandomSeed) = 100f + i;
				}

				// Kill index 1 (seed 101). The last record (seed 103) should swap into it.
				pool.Kill(1);

				Assert.That(pool.AliveCount, Is.EqualTo(3));
				Assert.That(pool.GetScalar(0, ParticleFields.RandomSeed), Is.EqualTo(100f));
				Assert.That(pool.GetScalar(1, ParticleFields.RandomSeed), Is.EqualTo(103f), "swap-back should move last into the hole");
				Assert.That(pool.GetScalar(2, ParticleFields.RandomSeed), Is.EqualTo(102f));
			}
		}

		[Test]
		public void ClearAll_ResetsAliveCount()
		{
			var layout = MakeLayout(ParticleFields.Position);
			using (var pool = new ParticlePool(layout, 4))
			{
				for (int i = 0; i < 4; i++)
					pool.TrySpawn(out _);
				pool.ClearAll();
				Assert.That(pool.AliveCount, Is.EqualTo(0));
			}
		}

		[Test]
		public void FieldAccessor_WritesAndReadsBack()
		{
			var layout = MakeLayout(ParticleFields.Position, ParticleFields.Velocity);
			using (var pool = new ParticlePool(layout, 2))
			{
				pool.TrySpawn(out var h);
				pool.GetVector3(h, ParticleFields.Position) = new System.Numerics.Vector3(1f, 2f, 3f);
				pool.GetVector3(h, ParticleFields.Velocity) = new System.Numerics.Vector3(4f, 5f, 6f);

				Assert.That(pool.GetVector3(h, ParticleFields.Position).X, Is.EqualTo(1f));
				Assert.That(pool.GetVector3(h, ParticleFields.Position).Z, Is.EqualTo(3f));
				Assert.That(pool.GetVector3(h, ParticleFields.Velocity).Y, Is.EqualTo(5f));
			}
		}

		[Test]
		public void Dispose_IsIdempotent()
		{
			var layout = MakeLayout(ParticleFields.Position);
			var pool = new ParticlePool(layout, 2);
			pool.Dispose();
			Assert.DoesNotThrow(() => pool.Dispose());
		}
	}
}
