namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Lifecycle state of a registry record. Published records resolve; retired
	/// records do not, and their slot generation was advanced at retirement so
	/// stale references stay invalid before and after slot reuse.
	/// </summary>
	internal enum IntrinsicRecordLifecycle
	{
		Published,
		Retired
	}

	/// <summary>
	/// One registry record's immutable content header: definition identity,
	/// exact revision, the sorted component schema ids with their typed-table
	/// row indices, the SHA-256 content hash, the record's single component-
	/// ownership domain, and the lifecycle state. Component values live in the
	/// per-component typed tables, never boxed in the header. Slot generation
	/// and lease bookkeeping are operational state kept beside the header, not
	/// serialized semantic state.
	/// </summary>
	internal struct IntrinsicRecordHeader
	{
		public IntrinsicDefinitionId DefinitionId;

		public uint Revision;

		/// <summary>Component schema ids, sorted ascending; binary-searched on reads.</summary>
		public uint[] ComponentIds;

		/// <summary>Typed-table row indices, parallel to <see cref="ComponentIds"/>.</summary>
		public int[] RowIndices;

		public byte[] ContentHash;

		/// <summary>The one component-ownership domain every record component belongs to.</summary>
		public string OwningDomain;

		public IntrinsicRecordLifecycle Lifecycle;
	}
}