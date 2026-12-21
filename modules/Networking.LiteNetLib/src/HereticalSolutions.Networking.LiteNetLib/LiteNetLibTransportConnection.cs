using System.Net;

namespace HereticalSolutions.Networking.LiteNetLib
{
	public class LiteNetLibTransportConnection : ITransportConnection
	{
		private readonly global::LiteNetLib.NetPeer netPeer;

		public LiteNetLibTransportConnection(int connectionId, global::LiteNetLib.NetPeer netPeer)
		{
			ConnectionId = connectionId;

			this.netPeer = netPeer;
		}

		public int ConnectionId { get; }

		public string RemoteEndPoint => netPeer?.Address?.ToString() ?? "unknown";

		public int Latency => netPeer?.Ping ?? 0;

		public global::LiteNetLib.NetPeer NetPeer => netPeer;
	}
}
