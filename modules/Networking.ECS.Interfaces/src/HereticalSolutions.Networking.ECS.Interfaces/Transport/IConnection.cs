using System;
using System.Collections.Generic;
using System.Net;
using HereticalSolutions.Networking.ECS.Transport;

namespace HereticalSolutions.Networking.ECS.Transport
{
    public interface IConnection
    {
        int Id { get; }
        IPEndPoint RemoteEndPoint { get; }
        int Ping { get; }
        EConnectionStatus Status { get; }
        object NativeHandle { get; }
    }
}
