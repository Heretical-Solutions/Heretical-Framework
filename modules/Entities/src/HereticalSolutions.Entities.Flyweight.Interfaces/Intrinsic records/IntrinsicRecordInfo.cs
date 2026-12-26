using System;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Metadata of one resolved intrinsic record: the definition it belongs to,
	/// its exact revision, its content hash, and the single component-ownership
	/// domain every component of the record belongs to. The content hash is a
	/// SHA-256 digest over the record's canonical content identity (schema version,
	/// definition identity, revision, and every component value in deterministic
	/// order); it validates payload identity and is not a secret or
	/// authentication mechanism. The hash array is owned by the registry;
	/// consumers must not mutate it.
	/// </summary>
	public readonly struct IntrinsicRecordInfo
	{
		public readonly IntrinsicDefinitionId DefinitionId;

		public readonly uint Revision;

		public readonly byte[] ContentHash;

		/// <summary>
		/// The component-ownership domain of the record: every component it
		/// supplies belongs to this one domain.
		/// </summary>
		public readonly string OwningDomain;

		public IntrinsicRecordInfo(
			IntrinsicDefinitionId definitionId,
			uint revision,
			byte[] contentHash,
			string owningDomain)
		{
			DefinitionId = definitionId;
			Revision = revision;
			ContentHash = contentHash;
			OwningDomain = owningDomain;
		}

		public override string ToString()
		{
			return IsValid
				? $"IntrinsicRecord({DefinitionId} rev:{Revision} domain:{OwningDomain} hash:{ContentHash.Length} bytes)"
				: "IntrinsicRecord(invalid)";
		}

		private bool IsValid => DefinitionId.IsValid && Revision != 0 && ContentHash != null;
	}
}