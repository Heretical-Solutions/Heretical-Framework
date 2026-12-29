using System;
using System.Net;
using LiteEntitySystem;
using LiteEntitySystem.Transport;
using LiteNetLib;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Server session composition: hosts a replication-library server manager over
	/// a LiteNetLib transport bound to explicit addresses (loopback by default),
	/// approves incoming connections by an optional shared key, registers players on
	/// connection, routes received packets through the manager's deserialization,
	/// and pumps the transport and the manager in one update. An inbound packet drop
	/// filter provides deterministic impairment for resync and loss testing; packets
	/// the filter rejects are never deserialized.
	/// </summary>
	public sealed class LesServerSession : ILiteNetEventListener, IDisposable
	{

		private readonly LiteNetManager netManager;
		private readonly ServerEntityManager entityManager;
		private readonly byte headerByte;
		private readonly string connectionKey;

		/// <summary>
		/// Creates a server session.
		/// </summary>
		/// <param name="typesMap">
		/// The network schema the server and every client must share.
		/// </param>
		/// <param name="headerByte">
		/// The protocol header byte distinguishing replication traffic on the
		/// transport.
		/// </param>
		/// <param name="framesPerSecond">The simulation tick rate.</param>
		/// <param name="sendRate">The state send rate relative to the tick rate.</param>
		/// <param name="connectionKey">
		/// The shared connection key; null or empty accepts every connection
		/// (loopback proof-only posture).
		/// </param>
		/// <param name="maxHistorySize">The per-player state history size.</param>
		/// <exception cref="ArgumentNullException">The schema is null.</exception>
		/// <exception cref="ArgumentOutOfRangeException">The tick rate is not positive.</exception>
		public LesServerSession(
			EntityTypesMap typesMap,
			byte headerByte,
			byte framesPerSecond,
			ServerSendRate sendRate,
			string connectionKey = null,
			MaxHistorySize maxHistorySize = MaxHistorySize.Size32)
		{
			if (typesMap == null)
				throw new ArgumentNullException(nameof(typesMap));

			if (framesPerSecond == 0)
				throw new ArgumentOutOfRangeException(nameof(framesPerSecond));

			this.headerByte = headerByte;
			this.connectionKey = connectionKey;
			entityManager = new ServerEntityManager(
				typesMap, headerByte, framesPerSecond, sendRate, maxHistorySize);
			netManager = new LiteNetManager(this);
			netManager.AutoRecycle = true;
		}

		/// <summary>The hosted server manager.</summary>
		public ServerEntityManager EntityManager => entityManager;

		/// <summary>The bound local port (valid after <see cref="Start"/>).</summary>
		public int ListenPort => netManager.LocalPort;

		/// <summary>
		/// Inbound packet drop filter: return true to drop the packet before header
		/// inspection and deserialization (deterministic impairment seam).
		/// </summary>
		public LesInboundPacketFilter InboundDropFilter { get; set; }

		/// <summary>
		/// Transport observability seam: enables or disables the hosted transport's
		/// built-in packet and byte counters so a measurement harness can read real
		/// wire counts. Connection approval, the replication path, and packet
		/// handling are unchanged; only the counters are toggled.
		/// </summary>
		public bool TransportStatisticsEnabled
		{
			get => netManager.EnableStatistics;
			set => netManager.EnableStatistics = value;
		}

		/// <summary>
		/// Reads a point-in-time snapshot of the hosted transport's packet and byte
		/// counters. Counters are only nonzero while
		/// <see cref="TransportStatisticsEnabled"/> is true.
		/// </summary>
		/// <returns>The transport counter snapshot.</returns>
		public LesTransportStatistics ReadTransportStatistics()
			=> new LesTransportStatistics(
				netManager.Statistics.PacketsSent,
				netManager.Statistics.PacketsReceived,
				netManager.Statistics.BytesSent,
				netManager.Statistics.BytesReceived);

		/// <summary>
		/// Starts the transport on the given addresses and port. Defaults bind both
		/// loopback families (127.0.0.1 and ::1 — loopback-only posture); port 0
		/// requests an ephemeral port.
		/// </summary>
		/// <param name="port">The port to bind; 0 requests an ephemeral port.</param>
		/// <param name="addressIPv4">
		/// The IPv4 address to bind; null defaults to the IPv4 loopback.
		/// </param>
		/// <param name="addressIPv6">
		/// The IPv6 address to bind; null defaults to the IPv6 loopback.
		/// </param>
		/// <returns>Whether the transport started.</returns>
		public bool Start(
			int port = 0,
			IPAddress addressIPv4 = null,
			IPAddress addressIPv6 = null)
		{
			return netManager.Start(
				addressIPv4 ?? IPAddress.Loopback,
				addressIPv6 ?? IPAddress.IPv6Loopback,
				port);
		}

		/// <summary>
		/// Polls the transport events: flushes queued sends and processes receives.
		/// Compose this with a tick driver that owns the manager update.
		/// </summary>
		public void PollTransport()
		{
			netManager.PollEvents();
		}

		/// <summary>
		/// Pumps the transport events and updates the server manager in one step.
		/// </summary>
		public void Update()
		{
			netManager.PollEvents();
			entityManager.Update();
		}

		/// <summary>Stops the transport.</summary>
		public void Dispose()
		{
			netManager.Stop();
		}

		/// <inheritdoc/>
		public void OnConnectionRequest(LiteConnectionRequest request)
		{
			if (string.IsNullOrEmpty(connectionKey))
				request.Accept();
			else
				request.AcceptIfKey(connectionKey);
		}

		/// <inheritdoc/>
		public void OnPeerConnected(LiteNetPeer peer)
		{
			var player = entityManager.AddPlayer(new LiteNetLibNetPeer(peer, true));
			if (player == null)
				peer.Disconnect();
		}

		/// <inheritdoc/>
		public void OnPeerDisconnected(LiteNetPeer peer, DisconnectInfo disconnectInfo)
		{
			if (peer.Tag is LiteNetLibNetPeer tagged)
				entityManager.RemovePlayer(tagged);
		}

		/// <inheritdoc/>
		public void OnNetworkReceive(LiteNetPeer peer, NetPacketReader reader, DeliveryMethod deliveryMethod)
		{
			// Peek (not Get): the drop filter and deserialization must observe the
			// same packet without the reader advancing between them.
			var packet = reader.PeekRemainingBytesSpan();

			if (InboundDropFilter != null && InboundDropFilter(packet))
				return;

			// The manager performs the header check; unregistered peers are skipped.
			if (peer.Tag is LiteNetLibNetPeer tagged)
				entityManager.Deserialize(tagged, packet);
		}

		/// <inheritdoc/>
		public void OnNetworkError(System.Net.IPEndPoint endPoint, System.Net.Sockets.SocketError socketError)
		{
			// Transport errors surface through disconnect handling; no session policy here.
		}

		/// <inheritdoc/>
		public void OnNetworkReceiveUnconnected(
			System.Net.IPEndPoint remoteEndPoint,
			NetPacketReader reader,
			UnconnectedMessageType messageType)
		{
			// Unconnected messages are not part of the replication protocol.
		}

		/// <inheritdoc/>
		public void OnNetworkLatencyUpdate(LiteNetPeer peer, int latency)
		{
			// Latency tracking is not part of the proof-of-integration slice.
		}

		/// <inheritdoc/>
		public void OnPeerAddressChanged(LiteNetPeer peer, System.Net.IPEndPoint previousAddress)
		{
			// Address changes are not part of the proof-of-integration slice.
		}

		/// <inheritdoc/>
		public void OnMessageDelivered(LiteNetPeer peer, object userData)
		{
			// Delivery acknowledgement is not part of the proof-of-integration slice.
		}
	}
}