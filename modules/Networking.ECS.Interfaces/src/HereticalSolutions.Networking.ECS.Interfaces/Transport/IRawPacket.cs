using System;
using HereticalSolutions.Networking.ECS.Transport;

namespace HereticalSolutions.Networking.ECS.Transport
{
    public interface IRawPacket : IDisposable
    {
        ReadOnlySpan<byte> Span { get; }
        EChannel Channel { get; }
        EDeliveryIntent Intent { get; }
        int Length { get; }
    }
}
