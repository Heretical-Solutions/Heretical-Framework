using System;
using System.Text;

namespace HereticalSolutions.Networking.LiteNetLib
{
	public class LiteNetLibHeaderParser : IPacketHeaderParser
	{
		public bool TryParsePacketId(ReadOnlySpan<byte> rawData, out string packetId, out int headerSize)
		{
			packetId = null;

			headerSize = 0;

			if (rawData.Length < 2)
			{
				return false;
			}

			ushort idLength = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(rawData);

			if (rawData.Length < 2 + idLength)
			{
				return false;
			}

			packetId = Encoding.UTF8.GetString(rawData.Slice(2, idLength));

			headerSize = 2 + idLength;

			return true;
		}

		public int WriteHeader(Span<byte> destination, string packetId)
		{
			var idBytes = Encoding.UTF8.GetBytes(packetId);

			if (destination.Length < 2 + idBytes.Length)
			{
				throw new ArgumentException(
					$"DESTINATION SPAN TOO SMALL. NEED {2 + idBytes.Length}, GOT {destination.Length}");
			}

			System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(destination, (ushort)idBytes.Length);

			idBytes.CopyTo(destination.Slice(2));

			return 2 + idBytes.Length;
		}
	}
}
