namespace HereticalSolutions.Handles
{
	/// <summary>
	/// Shared contract for generation-stamped resource handles. Implementations
	/// pair a slot identity with a generation counter that changes whenever the
	/// slot is recycled, so a handle issued before the recycle can be rejected
	/// instead of aliasing the new occupant (ABA-safe). Validity semantics are
	/// implementation-defined: a standalone resource handle treats generation 0
	/// as "never issued", while an entity reference derives validity from its
	/// slot id.
	/// </summary>
	public interface IHandle
	{
		/// <summary>Whether this handle currently identifies a live resource.</summary>
		bool IsValid { get; }

		/// <summary>Staleness guard: incremented whenever the underlying slot is recycled.</summary>
		int Generation { get; }
	}
}