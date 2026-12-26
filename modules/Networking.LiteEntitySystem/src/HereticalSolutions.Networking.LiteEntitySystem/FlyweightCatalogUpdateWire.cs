namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// The fixed-capacity unmanaged wire packing a replicated dynamic-catalog
	/// anchor carries for a runtime catalog update: a monotonic sequence, the
	/// payload length, and the update's canonical wire bytes. The struct is
	/// unmanaged with a fixed-size payload, so it rides the replication stream's
	/// raw-byte field synchronization: an unchanged update costs nothing after
	/// its first delivery, and any change delivers the whole bounded payload.
	/// <para>
	/// The capacity is the delivery bound: a catalog update whose canonical
	/// encoding exceeds it is refused honestly rather than truncated or grown
	/// without bound. Consumers needing larger updates compose a wider anchor
	/// field shape behind the same seam.
	/// </para>
	/// </summary>
	public unsafe struct FlyweightCatalogUpdateWire
	{
		/// <summary>
		/// The payload capacity in bytes: the largest canonical update encoding
		/// this wire packing carries.
		/// </summary>
		public const int MaxPayloadBytes = 1024;

		/// <summary>
		/// The delivery sequence: strictly increasing per delivered update, zero
		/// when no update has been delivered yet.
		/// </summary>
		public int Sequence;

		/// <summary>The number of valid payload bytes carried.</summary>
		public int PayloadLength;

		/// <summary>The canonical update encoding, up to <see cref="MaxPayloadBytes"/> bytes.</summary>
		public fixed byte Payload[MaxPayloadBytes];
	}
}