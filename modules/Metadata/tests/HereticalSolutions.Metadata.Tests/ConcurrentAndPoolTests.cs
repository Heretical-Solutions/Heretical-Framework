using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Metadata;

namespace HereticalSolutions.Metadata.Tests
{
	[TestFixture]
	public class ConcurrentAndPoolTests
	{
		private class Payload
		{
			public int Number;
		}

		[Test]
		public void Concurrent_ParallelSetAddRemove_NoCorruption()
		{
			var metadata = new ConcurrentTypeKeyedMetadata();

			const int iterations = 500;

			Parallel.For(
				0,
				iterations,
				i =>
				{
					metadata.Set<Payload>(new Payload { Number = i });

					Assert.IsTrue(metadata.TryGet<Payload>(out var payload));
					Assert.NotNull(payload);
				});

			Assert.IsTrue(metadata.Has<Payload>());

			Parallel.For(
				0,
				iterations,
				i =>
				{
					if (i % 2 == 0)
						metadata.Remove<Payload>();

					metadata.Set<Payload>(new Payload { Number = i });
				});

			Assert.IsTrue(metadata.Has<Payload>());
		}

		[Test]
		public void Concurrent_TryAdd_OnlyOneWins()
		{
			var metadata = new ConcurrentTypeKeyedMetadata();

			int wins = 0;

			Parallel.For(
				0,
				100,
				i =>
				{
					if (metadata.TryAdd<Payload>(new Payload { Number = i }))
						Interlocked.Increment(ref wins);
				});

			Assert.AreEqual(1, wins);
		}

		[Test]
		public void Pool_RentDispose_ReusesContainers()
		{
			var pool = new MetadataPool(capacity: 2);

			var lease1 = pool.Rent();
			lease1.Set<Payload>(new Payload { Number = 42 });

			lease1.Dispose();

			var lease2 = pool.Rent();

			// A disposed lease's container must be cleared before reuse.
			Assert.IsFalse(lease2.Has<Payload>());

			lease2.Dispose();
		}

		[Test]
		public void PoolLease_UseAfterDispose_Throws()
		{
			var pool = new MetadataPool();

			var lease = pool.Rent();

			lease.Dispose();

			Assert.Throws<ObjectDisposedException>(() => lease.Has<Payload>());
			Assert.Throws<ObjectDisposedException>(() => lease.Set<Payload>(new Payload()));
		}

		[Test]
		public void PoolLease_DoubleDispose_IsSafe()
		{
			var pool = new MetadataPool();

			var lease = pool.Rent();

			lease.Dispose();

			Assert.DoesNotThrow(() => lease.Dispose());
		}
	}
}
