using System;
using System.Net;

namespace HereticalSolutions.Networking.ECS.Transport
{
    public enum EPeerStatus : byte
    {
        Offline,
        Starting,
        Running,
        Stopping,
    }

    public enum EConnectionStatus : byte
    {
        Disconnected,
        Connecting,
        Connected,
        Disconnecting,
    }

    public enum EConnectResult : byte
    {
        Success,
        Timeout,
        Rejected,
        Error,
    }

    public enum DisconnectReason : byte
    {
        Unknown = 0,
        Timeout,
        RemoteRequested,
        LocalRequested,
        ConnectionRejected,
        ProtocolError,
        Kicked,
        ServerShutdown,
    }

    public enum ENetEventKind : byte
    {
        Connected,
        Disconnected,
        Packet,
        LatencyUpdated,
        Unconnected,
        Error,
    }
}
