using System;

namespace HereticalSolutions.Networking.ECS.Batching
{
    public interface IPacketCompressor
    {
        string Name { get; }
        bool TryCompress(ReadOnlySpan<byte> input, Span<byte> output, out int written);
        bool TryDecompress(ReadOnlySpan<byte> input, Span<byte> output, out int written);
        int EstimateMaxCompressed(int input);
    }
}
