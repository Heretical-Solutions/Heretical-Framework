namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// An immutable count of elements to allocate (e.g. for initial population).
	/// Self-contained within the pool policy so the policy object has no external
	/// coupling to the allocation descriptor system.
	/// </summary>
	public readonly struct AllocationAmount
	{
		/// <summary>The number of elements. Zero means none.</summary>
		public readonly int Count;

		private AllocationAmount(
			int count)
		{
			Count = count;
		}

		/// <summary>An amount of zero elements.</summary>
		public static AllocationAmount Zero() => new AllocationAmount(0);

		/// <summary>An amount of one element.</summary>
		public static AllocationAmount One() => new AllocationAmount(1);

		/// <summary>A fixed amount of <paramref name="count"/> elements.</summary>
		public static AllocationAmount Fixed(
			int count)
			=> new AllocationAmount(count);
	}
}
