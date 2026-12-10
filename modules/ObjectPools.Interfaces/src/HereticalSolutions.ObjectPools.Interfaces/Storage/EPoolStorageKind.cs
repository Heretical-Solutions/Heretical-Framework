namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// The storage strategy kinds available for a pool.
	/// </summary>
	public enum EPoolStorageKind
	{
		/// <summary>Last-in-first-out stack.</summary>
		STACK,

		/// <summary>First-in-first-out queue.</summary>
		QUEUE,

		/// <summary>Intrusive linked list (O(1) unlink).</summary>
		LINKED_LIST,

		/// <summary>Dense packed array (indexed access to live elements).</summary>
		PACKED_ARRAY
	}
}
