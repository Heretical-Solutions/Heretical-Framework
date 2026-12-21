using System;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Predicate over an inbound transport packet. Returning true drops the packet
	/// before header inspection and deserialization — the deterministic impairment
	/// seam used to exercise resync and loss behavior in tests.
	/// </summary>
	/// <param name="packet">The raw inbound packet bytes.</param>
	/// <returns>Whether the packet is dropped.</returns>
	public delegate bool LesInboundPacketFilter(ReadOnlySpan<byte> packet);
}