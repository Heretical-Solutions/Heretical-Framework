using System;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// One entry of the versioned public intrinsic catalog: the compact numeric
	/// alias the wire references the entry by, the exact definition identity and
	/// revision it names, the pinned SHA-256 content hash, the component schema
	/// (the sorted component schema ids with the parallel registry-local
	/// ordinals suppression is keyed by), the owning component-ownership domain,
	/// and the wire representation — the canonical encoding of every component
	/// value (parallel to the schema ids), the same canonical encoding the
	/// pinned content hash covers. Entries are immutable once constructed; the
	/// arrays are owned by the entry and consumers must not mutate them.
	/// </summary>
	public sealed class IntrinsicCatalogEntry
	{
		/// <summary>
		/// The compact numeric alias the wire references this entry by: 1-based,
		/// unique within the catalog, and stable across processes that build the
		/// same catalog content (aliases are assigned deterministically from the
		/// entry order). An alias is catalog-scoped content identity, never a
		/// durable registry handle.
		/// </summary>
		public readonly int Alias;

		/// <summary>The definition identity the entry names.</summary>
		public readonly IntrinsicDefinitionId DefinitionId;

		/// <summary>The exact revision the entry names.</summary>
		public readonly uint Revision;

		/// <summary>
		/// The pinned SHA-256 content hash over the record's canonical content
		/// identity. The hash array is owned by the entry; consumers must not
		/// mutate it.
		/// </summary>
		public readonly byte[] ContentHash;

		/// <summary>
		/// The record's component schema ids, sorted ascending. Empty for a
		/// component-less record.
		/// </summary>
		public readonly uint[] ComponentIds;

		/// <summary>
		/// The registry-local ordinals of the schema ids, parallel to
		/// <see cref="ComponentIds"/>: suppression metadata is keyed by these
		/// stable ordinals.
		/// </summary>
		public readonly int[] ComponentOrdinals;

		/// <summary>
		/// The record's owning component-ownership domain, or null for a
		/// component-less record.
		/// </summary>
		public readonly string OwningDomain;

		/// <summary>
		/// The wire representation: the canonical encoding of every component
		/// value, parallel to <see cref="ComponentIds"/> — the same canonical
		/// encoding (built-in or payload-policy) the pinned content hash covers.
		/// Each byte array is owned by the entry; consumers must not mutate it.
		/// </summary>
		public readonly byte[][] WireRepresentation;

		public IntrinsicCatalogEntry(
			int alias,
			IntrinsicDefinitionId definitionId,
			uint revision,
			byte[] contentHash,
			uint[] componentIds,
			int[] componentOrdinals,
			string owningDomain,
			byte[][] wireRepresentation)
		{
			if (alias < 1)
				throw new ArgumentOutOfRangeException(
					nameof(alias),
					"A catalog entry alias must be a positive 1-based number.");

			if (!definitionId.IsValid)
				throw new ArgumentException(
					"A catalog entry must name a valid intrinsic definition identity.",
					nameof(definitionId));

			if (revision == 0)
				throw new ArgumentOutOfRangeException(
					nameof(revision),
					"A catalog entry must name a non-zero revision.");

			if (contentHash == null || contentHash.Length == 0)
				throw new ArgumentException(
					"A catalog entry must carry its pinned content hash.",
					nameof(contentHash));

			if (componentIds == null)
				throw new ArgumentException(
					"A catalog entry's component schema ids must not be null.",
					nameof(componentIds));

			if (componentOrdinals == null || componentOrdinals.Length != componentIds.Length)
				throw new ArgumentException(
					"A catalog entry's component ordinals must be parallel to its component schema ids.",
					nameof(componentOrdinals));

			if (wireRepresentation == null || wireRepresentation.Length != componentIds.Length)
				throw new ArgumentException(
					"A catalog entry's wire representation must be parallel to its component schema ids.",
					nameof(wireRepresentation));

			for (int i = 0; i < wireRepresentation.Length; i++)
			{
				if (wireRepresentation[i] == null)
					throw new ArgumentException(
						$"A catalog entry's wire representation carries a null canonical encoding at component index {i}.",
						nameof(wireRepresentation));
			}

			Alias = alias;
			DefinitionId = definitionId;
			Revision = revision;
			ContentHash = (byte[])contentHash.Clone();
			ComponentIds = (uint[])componentIds.Clone();
			ComponentOrdinals = (int[])componentOrdinals.Clone();
			OwningDomain = owningDomain;

			var wire = new byte[wireRepresentation.Length][];
			for (int i = 0; i < wireRepresentation.Length; i++)
				wire[i] = (byte[])wireRepresentation[i].Clone();
			WireRepresentation = wire;
		}

		public override string ToString()
		{
			return $"IntrinsicCatalogEntry(alias:{Alias} {DefinitionId} rev:{Revision} components:{ComponentIds.Length})";
		}
	}
}