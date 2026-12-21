using System.IO;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Pluggable payload deserialization seam: raw bytes → deserializer → cached
	/// payload. Registered per type tag; the entry's type tag selects
	/// the deserializer. Implementations must be deterministic and must not retain
	/// the stream (it is disposed by the caller after deserialization).
	///
	/// <para>Typed DTO payloads can be produced by serializer-backed deserializers
	/// registered per format tag; materializers (DTO → host product) are the seam
	/// built on top of deserialization.</para>
	/// </summary>
	public interface IPayloadDeserializer
	{
		/// <summary>
		/// Thread affinity declaration. True when <see cref="Deserialize"/> is safe to call
		/// from a worker thread — the async acquire path then deserializes
		/// off-main-thread. False (the safe default for materializer-adjacent or
		/// shared-state deserializers) forces the work onto the ticking thread.
		/// Implementations that access no mutable shared state and touch only the
		/// passed-in stream should return true.
		/// </summary>
		bool CanDeserializeOffMainThread { get; }

		/// <summary>
		/// Produces the payload from the raw entry bytes. The stream is positioned
		/// at the start of the raw (already decompressed, checksum-verified) payload
		/// and is exactly the raw payload length.
		/// </summary>
		object Deserialize(Stream payload, string typeTag);
	}
}
