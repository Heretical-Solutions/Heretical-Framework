using System;
using LiteEntitySystem;
using LiteEntitySystem.Transport;
using LiteNetLib;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Client session composition: connects a LiteNetLib transport to a server
	/// session, creates the replication-library client manager on connection, routes
	/// received packets through the manager's deserialization, and pumps the
	/// transport and the manager in one update. An inbound packet drop filter
	/// provides deterministic impairment for resync and loss testing; packets the
	/// filter rejects are never deserialized.
	/// </summary>
	public sealed class LesClientSession : ILiteNetEventListener, IDisposable
	{
		private readonly EntityTypesMap typesMap;
		private readonly byte headerByte;
		private readonly string connectionKey;
		private readonly MaxHistorySize maxHistorySize;

		private LiteNetManager netManager;
		private ClientEntityManager entityManager;
		private bool connectionEstablished;
		private bool transportStatisticsEnabled;

		/// <summary>
		/// Creates a client session.
		/// </summary>
		/// <param name="typesMap">
		/// The network schema the server and every client must share.
		/// </param>
		/// <param name="headerByte">
		/// The protocol header byte distinguishing replication traffic on the
		/// transport.
		/// </param>
		/// <param name="connectionKey">
		/// The shared connection key the server expects; null or empty sends none.
		/// </param>
		/// <param name="maxHistorySize">The client state history size.</param>
		/// <exception cref="ArgumentNullException">The schema is null.</exception>
		public LesClientSession(
			EntityTypesMap typesMap,
			byte headerByte,
			string connectionKey = null,
			MaxHistorySize maxHistorySize = MaxHistorySize.Size32)
		{
			if (typesMap == null)
				throw new ArgumentNullException(nameof(typesMap));

			this.typesMap = typesMap;
			this.headerByte = headerByte;
			this.connectionKey = connectionKey;
			this.maxHistorySize = maxHistorySize;
		}

		/// <summary>
		/// The hosted client manager; present from the connection attempt until the
		/// connection ends. The manager is created eagerly because the server may
		/// send the initial baseline as soon as the connection is accepted, which
		/// can precede the connected event being polled; data packets themselves
		/// only arrive once the connection is established.
		/// </summary>
		public ClientEntityManager EntityManager => entityManager;

		/// <summary>Whether the connection is established and live.</summary>
		public bool IsConnected => entityManager != null && connectionEstablished;

		/// <summary>
		/// Inbound packet drop filter: return true to drop the packet before header
		/// inspection and deserialization (deterministic impairment seam).
		/// </summary>
		public LesInboundPacketFilter InboundDropFilter { get; set; }

		/// <summary>
		/// Transport observability seam: enables or disables the hosted transport's
		/// built-in packet and byte counters so a measurement harness can read real
		/// wire counts. Connection approval, the replication path, and packet
		/// handling are unchanged; only the counters are toggled. Setting this
		/// before <see cref="Connect"/> is retained and applied when the transport
		/// is created.
		/// </summary>
		public bool TransportStatisticsEnabled
		{
			get => netManager != null ? netManager.EnableStatistics : transportStatisticsEnabled;
			set
			{
				transportStatisticsEnabled = value;
				if (netManager != null)
					netManager.EnableStatistics = value;
			}
		}

		/// <summary>
		/// Reads a point-in-time snapshot of the hosted transport's packet and byte
		/// counters, or a zero snapshot when no transport is hosted yet. Counters
		/// are only nonzero while <see cref="TransportStatisticsEnabled"/> is true.
		/// </summary>
		/// <returns>The transport counter snapshot.</returns>
		public LesTransportStatistics ReadTransportStatistics()
		{
			if (netManager == null)
				return default;

			return new LesTransportStatistics(
				netManager.Statistics.PacketsSent,
				netManager.Statistics.PacketsReceived,
				netManager.Statistics.BytesSent,
				netManager.Statistics.BytesReceived);
		}

		/// <summary>
		/// Starts the transport and connects to the server.
		/// </summary>
		/// <param name="address">The server address.</param>
		/// <param name="port">The server port.</param>
		/// <returns>Whether the connection attempt started.</returns>
		/// <exception cref="InvalidOperationException">The session already started.</exception>
		public bool Connect(string address, int port)
		{
			if (netManager != null)
				throw new InvalidOperationException("Client session already started.");

			netManager = new LiteNetManager(this);
			netManager.AutoRecycle = true;
			netManager.EnableStatistics = transportStatisticsEnabled;
			netManager.Start();

			var peer = netManager.Connect(address, port, connectionKey ?? string.Empty);
			if (peer == null)
				return false;

			entityManager = new ClientEntityManager(
				typesMap, new LiteNetLibNetPeer(peer, false), headerByte, maxHistorySize);
			return true;
		}

		/// <summary>
		/// Polls the transport events: flushes queued sends and processes receives.
		/// Compose this with a tick driver that owns the manager update.
		/// </summary>
		public void PollTransport()
		{
			netManager?.PollEvents();
		}

		/// <summary>
		/// Pumps the transport events and updates the client manager in one step.
		/// </summary>
		public void Update()
		{
			netManager?.PollEvents();
			entityManager?.Update();
		}

		/// <summary>Stops the transport.</summary>
		public void Dispose()
		{
			netManager?.Stop();
			netManager = null;
			entityManager = null;
			connectionEstablished = false;
		}

		/// <inheritdoc/>
		public void OnPeerConnected(LiteNetPeer peer)
		{
			connectionEstablished = true;
		}

		/// <inheritdoc/>
		public void OnPeerDisconnected(LiteNetPeer peer, DisconnectInfo disconnectInfo)
		{
			connectionEstablished = false;
			entityManager?.Reset();
			entityManager = null;
		}

		/// <inheritdoc/>
		public void OnNetworkReceive(LiteNetPeer peer, NetPacketReader reader, DeliveryMethod deliveryMethod)
		{
			if (entityManager == null)
				return;

			// Peek (not Get): the drop filter and deserialization must observe the
			// same packet without the reader advancing between them.
			var packet = reader.PeekRemainingBytesSpan();

			if (InboundDropFilter != null && InboundDropFilter(packet))
				return;

			// The manager performs the header check.
			entityManager.Deserialize(packet);
		}

		/// <inheritdoc/>
		public void OnConnectionRequest(LiteConnectionRequest request)
		{
			// Client sessions never accept connections.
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