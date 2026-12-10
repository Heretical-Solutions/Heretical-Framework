namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Capability and kind declaration of a format serializer. Flags are
	/// mandatory and verified against the checked-in matrix by the
	/// guard test — forgetting an override fails the build.
	/// </summary>
	public interface IFormat
	{
		/// <summary>
		/// Whether the format writes/reads one value per call onto an open stream
		/// (SeqBinary) rather than producing/consuming whole documents. Drives the
		/// whole-DTO vs member-by-member arbitration.
		/// </summary>
		bool IsSequential { get; }

		/// <summary>Whether the format handles arbitrary objects (POCOs/DTOs).</summary>
		bool CanHandleObjects { get; }

		/// <summary>Whether the format round-trips runtime type information natively.</summary>
		bool CanHandleTypes { get; }

		/// <summary>Whether the format round-trips null values.</summary>
		bool CanHandleNull { get; }

		/// <summary>Whether the format handles collections natively or via embedding (CSV).</summary>
		bool CanHandleCollections { get; }

		/// <summary>Whether the format round-trips DateTime natively.</summary>
		bool CanHandleDateTime { get; }
	}
}
