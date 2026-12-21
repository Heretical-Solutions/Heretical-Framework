using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

using HereticalSolutions.Logging;

using LNL = global::LiteNetLib;

namespace HereticalSolutions.Networking.LiteNetLib
{
	public class LiteNetLibTransportAdapter
		: ITransportAdapter,
		  LNL.INetEventListener
	{
		private readonly ILogger logger;

		private readonly LNL.NetManager netManager;

		private readonly LiteNetLibTransportEventQueue eventQueue;

		private readonly List<ITransportConnection> connections;

		private readonly Dictionary<int, LiteNetLibTransportConnection> connectionMap;

		private readonly object connectionsLock;

		private int nextConnectionId;

		private bool isRunning;

		public bool IsRunning => isRunning;

		public IReadOnlyList<ITransportConnection> Connections
		{
			get
			{
				lock (connectionsLock)
				{
					return connections.AsReadOnly();
				}
			}
		}

		public LiteNetLibTransportAdapter(
			ILogger logger = null,
			int channelsCount = 16)
		{
			this.logger = logger;

			eventQueue = new LiteNetLibTransportEventQueue();

			connections = new List<ITransportConnection>();

			connectionMap = new Dictionary<int, LiteNetLibTransportConnection>();

			connectionsLock = new object();

			nextConnectionId = 1;

			netManager = new LNL.NetManager(this)
			{
				ChannelsCount = (byte)channelsCount,
				UnconnectedMessagesEnabled = true,
				PingInterval = 1000,
				DisconnectTimeout = 5000,
				ReconnectDelay = 500,
				MaxConnectAttempts = 5,
			};

			isRunning = false;
		}

		public void StartHost(int port, int maxConnections)
		{
			if (isRunning)
			{
				logger?.Prepare<LiteNetLibTransportAdapter>(ESeverity.WARNING)
					.Log("TRANSPORT ADAPTER ALREADY RUNNING");

				return;
			}

			try
			{
				netManager.Start(port);

				isRunning = true;

				logger?.Prepare<LiteNetLibTransportAdapter>(ESeverity.INFO)
					.Log(
						$"LITENETLIB HOST STARTED ON PORT {port}");
			}
			catch (Exception ex)
			{
				logger?.Prepare<LiteNetLibTransportAdapter>(ESeverity.ERROR)
					.Log(
						$"FAILED TO START HOST ON PORT {port}: {ex.Message}");
			}
		}

		public void StartClient(string address, int port)
		{
			if (isRunning)
			{
				logger?.Prepare<LiteNetLibTransportAdapter>(ESeverity.WARNING)
					.Log("TRANSPORT ADAPTER ALREADY RUNNING");

				return;
			}

			try
			{
				netManager.Start();

				isRunning = true;

				netManager.Connect(address, port, string.Empty);

				logger?.Prepare<LiteNetLibTransportAdapter>(ESeverity.INFO)
					.Log(
						$"LITENETLIB CLIENT CONNECTING TO {address}:{port}");
			}
			catch (Exception ex)
			{
				logger?.Prepare<LiteNetLibTransportAdapter>(ESeverity.ERROR)
					.Log(
						$"FAILED TO START CLIENT TO {address}:{port}: {ex.Message}");
			}
		}

		public void Stop()
		{
			if (!isRunning)
			{
				return;
			}

			isRunning = false;

			netManager.Stop();

			lock (connectionsLock)
			{
				foreach (var conn in connections)
				{
					eventQueue.EnqueueDisconnected(conn.ConnectionId, "LocalRequested");
				}

				connections.Clear();

				connectionMap.Clear();
			}

			logger?.Prepare<LiteNetLibTransportAdapter>(ESeverity.INFO)
				.Log("LITENETLIB TRANSPORT STOPPED");
		}

		public void Poll()
		{
			if (!isRunning)
			{
				return;
			}

			netManager.PollEvents();
		}

		public bool TryDequeueEvent(out ITransportEvent transportEvent)
		{
			return eventQueue.TryDequeue(out transportEvent);
		}

		public void Send(int connectionId, ReadOnlySpan<byte> payload, EDeliveryIntent intent)
		{
			if (!isRunning)
			{
				return;
			}

			lock (connectionsLock)
			{
				if (!connectionMap.TryGetValue(connectionId, out var conn))
				{
					return;
				}

				if (conn.NetPeer == null)
				{
					return;
				}

				var deliveryMethod = DeliveryIntentMapper.ToLiteNetLib(intent);

				conn.NetPeer.Send(payload.ToArray(), deliveryMethod);
			}
		}

		public void Broadcast(ReadOnlySpan<byte> payload, EDeliveryIntent intent)
		{
			if (!isRunning)
			{
				return;
			}

			var deliveryMethod = DeliveryIntentMapper.ToLiteNetLib(intent);

			var data = payload.ToArray();

			lock (connectionsLock)
			{
				foreach (var conn in connections)
				{
					var lnlConn = conn as LiteNetLibTransportConnection;

					if (lnlConn?.NetPeer != null)
					{
						lnlConn.NetPeer.Send(data, deliveryMethod);
					}
				}
			}
		}

		public void Dispose()
		{
			Stop();
		}

		#region LNL.INetEventListener

		void LNL.INetEventListener.OnPeerConnected(LNL.NetPeer peer)
		{
			var conn = new LiteNetLibTransportConnection(nextConnectionId++, peer);

			lock (connectionsLock)
			{
				connections.Add(conn);

				connectionMap[conn.ConnectionId] = conn;
			}

			eventQueue.EnqueueConnected(conn.ConnectionId);

			logger?.Prepare<LiteNetLibTransportAdapter>(ESeverity.INFO)
				.Log(
					$"PEER CONNECTED: {conn.RemoteEndPoint} (ID={conn.ConnectionId})");
		}

		void LNL.INetEventListener.OnPeerDisconnected(
			LNL.NetPeer peer,
			LNL.DisconnectInfo disconnectInfo)
		{
			LiteNetLibTransportConnection conn = null;

			lock (connectionsLock)
			{
				foreach (var c in connections)
				{
					var lnl = c as LiteNetLibTransportConnection;

					if (lnl?.NetPeer == peer)
					{
						conn = lnl;

						break;
					}
				}

				if (conn != null)
				{
					connections.Remove(conn);

					connectionMap.Remove(conn.ConnectionId);
				}
			}

			var reason = ToDisconnectReason(disconnectInfo.Reason);

			eventQueue.EnqueueDisconnected(
				conn?.ConnectionId ?? -1,
				reason.ToString());

			logger?.Prepare<LiteNetLibTransportAdapter>(ESeverity.INFO)
				.Log(
					$"PEER DISCONNECTED: {peer.Address} REASON={reason}");
		}

		void LNL.INetEventListener.OnNetworkError(IPEndPoint endPoint, SocketError socketError)
		{
			eventQueue.EnqueueError(-1);

			logger?.Prepare<LiteNetLibTransportAdapter>(ESeverity.ERROR)
				.Log(
					$"NETWORK ERROR: {endPoint} SOCKET_ERROR={socketError}");
		}

		void LNL.INetEventListener.OnNetworkReceive(
			LNL.NetPeer peer,
			LNL.NetPacketReader reader,
			byte channelNumber,
			LNL.DeliveryMethod deliveryMethod)
		{
			var available = reader.AvailableBytes;

			if (available <= 0)
			{
				return;
			}

			var buffer = new byte[available];

			reader.GetBytes(buffer, 0, available);

			var connectionId = GetConnectionId(peer);

			eventQueue.EnqueuePacket(connectionId, buffer);
		}

		void LNL.INetEventListener.OnNetworkReceiveUnconnected(
			IPEndPoint remoteEndPoint,
			LNL.NetPacketReader reader,
			LNL.UnconnectedMessageType messageType)
		{
		}

		void LNL.INetEventListener.OnNetworkLatencyUpdate(LNL.NetPeer peer, int latency)
		{
			var connectionId = GetConnectionId(peer);

			eventQueue.EnqueueLatencyUpdated(connectionId, latency);
		}

		void LNL.INetEventListener.OnConnectionRequest(LNL.ConnectionRequest request)
		{
			request.AcceptIfKey(string.Empty);
		}

		#endregion

		private int GetConnectionId(LNL.NetPeer peer)
		{
			lock (connectionsLock)
			{
				foreach (var conn in connections)
				{
					var lnl = conn as LiteNetLibTransportConnection;

					if (lnl?.NetPeer == peer)
					{
						return conn.ConnectionId;
					}
				}
			}

			return -1;
		}

		private static LNL.DisconnectReason ToLiteNetLibDisconnectReason(string reason)
		{
			if (string.IsNullOrEmpty(reason))
			{
				return LNL.DisconnectReason.RemoteConnectionClose;
			}

			if (Enum.TryParse<LNL.DisconnectReason>(reason, out var result))
			{
				return result;
			}

			return LNL.DisconnectReason.RemoteConnectionClose;
		}

		private static string ToDisconnectReason(LNL.DisconnectReason lnlReason)
		{
			return lnlReason switch
			{
				LNL.DisconnectReason.Timeout => "Timeout",
				LNL.DisconnectReason.RemoteConnectionClose => "RemoteRequested",
				LNL.DisconnectReason.ConnectionRejected => "ConnectionRejected",
				LNL.DisconnectReason.PeerNotFound => "Unknown",
				LNL.DisconnectReason.InvalidProtocol => "ProtocolError",
				_ => "Unknown",
			};
		}
	}
}
