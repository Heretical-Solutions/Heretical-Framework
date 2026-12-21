namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Result of one integrity check (spec §8): held handles == resident
	/// cells == adapter-presented instances, and total reservations == sum of
	/// resident estimates.
	/// </summary>
	public readonly struct IntegrityReport
	{
		/// <summary>Number of load handles currently held.</summary>
		public readonly int HeldHandles;

		/// <summary>Number of resident cells.</summary>
		public readonly int ResidentCells;

		/// <summary>Number of cells with instances presented.</summary>
		public readonly int PresentedInstances;

		/// <summary>Total reserved bytes.</summary>
		public readonly long TotalReservedBytes;

		/// <summary>Sum of resident cell estimates.</summary>
		public readonly long SumOfResidentEstimates;

		/// <summary>True when every invariant holds.</summary>
		public readonly bool IsBalanced;

		public IntegrityReport(
			int heldHandles,
			int residentCells,
			int presentedInstances,
			long totalReservedBytes,
			long sumOfResidentEstimates,
			bool isBalanced)
		{
			HeldHandles = heldHandles;
			ResidentCells = residentCells;
			PresentedInstances = presentedInstances;
			TotalReservedBytes = totalReservedBytes;
			SumOfResidentEstimates = sumOfResidentEstimates;
			IsBalanced = isBalanced;
		}
	}

	/// <summary>
	/// Per-pass integrity verification (spec §8). Any imbalance throws
	/// immediately in tests and logs loudly in dev builds.
	/// </summary>
	public interface IStreamingIntegrityChecker
	{
		/// <summary>Verifies the invariants and returns the report.</summary>
		IntegrityReport Check();

		/// <summary>Verifies the invariants; throws when imbalanced.</summary>
		void AssertBalanced();
	}
}
