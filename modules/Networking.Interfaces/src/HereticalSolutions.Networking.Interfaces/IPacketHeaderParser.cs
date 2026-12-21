using System;

namespace HereticalSolutions.Networking
{
	public interface IPacketHeaderParser
	{
		bool TryParsePacketId(ReadOnlySpan<byte> rawData, out string packetId, out int headerSize);

		int WriteHeader(Span<byte> destination, string packetId);
	}
}
