using HereticalSolutions.ObjectPools;
using HereticalSolutions.Allocations;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Pool for SpawnRequest backed by the object-pools runtime.
	/// Pushed requests are Reset so the next Pop sees defaults.
	/// </summary>
	public sealed class SpawnRequestPool
	{
		private readonly IPool<SpawnRequest> pool;

		public SpawnRequestPool(IPool<SpawnRequest> pool)
		{
			this.pool = pool;
		}

		/// <summary>Default pool: unbounded growing stack pool.</summary>
		public static SpawnRequestPool CreateDefault()
		{
			var allocationContext = new AllocationContext<SpawnRequest>(
				default,
				() => new SpawnRequest(),
				null);

			var core = new PoolCore<SpawnRequest>(
				new StackStorage<SpawnRequest>(0),
				PoolPolicy.Default,
				allocationContext,
				NullSyncStrategy.Instance,
				null);

			return new SpawnRequestPool(core);
		}

		public SpawnRequest Pop() => pool.Pop();

		public void Push(SpawnRequest request)
		{
			request.Reset();
			pool.Push(request);
		}
	}
}
