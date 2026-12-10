namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Serialization seam for the versioned checkpoint DTO (spec §7, D2).
	/// The D2 resolution targets PersistenceV3 JSON; while PersistenceV3 has no
	/// referenceable asmdef, a minimal deterministic hand-rolled JSON codec fills
	/// this seam (see <c>CheckpointJsonSerializer</c> in the core assembly).
	/// </summary>
	public interface ICheckpointSerializer
	{
		/// <summary>Serializes the checkpoint deterministically (fixed field order).</summary>
		string Serialize(TransferCheckpoint checkpoint);

		/// <summary>
		/// Deserializes a checkpoint. Unknown fields are ignored for forward-compat;
		/// missing required fields and malformed content throw
		/// <see cref="CheckpointSerializationException"/>. An unsupported schema
		/// version throws <see cref="CheckpointVersionException"/>.
		/// </summary>
		TransferCheckpoint Deserialize(string text);
	}
}
