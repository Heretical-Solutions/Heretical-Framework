using System;

namespace HereticalSolutions.Networking.ECS.Batching
{
    public interface IPacketBuilder
    {
        int SafeMtu { get; }
        int CurrentSize { get; }
        int Remaining => SafeMtu - CurrentSize;

        void Begin(HereticalSolutions.Networking.ECS.Transport.EChannel channel, HereticalSolutions.Networking.ECS.Transport.EDeliveryIntent intent);
        void Write(ReadOnlySpan<byte> data);
        bool TryFlushIfFull(HereticalSolutions.Networking.ECS.Transport.IConnection target);
        void Flush(HereticalSolutions.Networking.ECS.Transport.IConnection target);
    }

    public interface IPacketFragmenter
    {
        bool CanFragment(HereticalSolutions.Networking.ECS.Transport.EChannel channel, HereticalSolutions.Networking.ECS.Transport.EDeliveryIntent intent);
        void SendFragmented(HereticalSolutions.Networking.ECS.Transport.IConnection target, ReadOnlySpan<byte> data, HereticalSolutions.Networking.ECS.Transport.EChannel channel, HereticalSolutions.Networking.ECS.Transport.EDeliveryIntent intent);
    }
}
