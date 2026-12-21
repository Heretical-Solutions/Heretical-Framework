using System;
using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.Core
{
	public class NetworkEngine : INetworkEngine
	{
		private ITransportAdapter transport;

		private IProtocolGraphConfig config;

		private IHandlerRegistry handlerRegistry;

		private IPacketHeaderParser headerParser;

		private GlobalGuard globalGuard;

		private PacketRouter packetRouter;

		private readonly List<SubSystemExecutor> subSystemExecutors;

		private INetworkEngineContext engineContext;

		private readonly ILogger logger;

		private bool isRunning;

		public bool IsRunning => isRunning;

		public string GlobalState => globalGuard?.CurrentState;

		public IReadOnlyList<ISubSystemGetContext> SubSystems
		{
			get
			{
				var result = new List<ISubSystemGetContext>();

				if (subSystemExecutors != null)
				{
					foreach (var subSystem in subSystemExecutors)
						result.Add(subSystem);
				}

				return result;
			}
		}

		public event Action<string, string> OnGlobalStateChanged;

		public event Action<string, string, string> OnSubSystemStateChanged;

		public event Action<int> OnConnectionEstablished;

		public event Action<int, string> OnConnectionLost;

		public NetworkEngine(
			IPacketHeaderParser headerParser,
			ILogger logger = null)
		{
			this.headerParser = headerParser ?? throw new ArgumentNullException(nameof(headerParser));

			this.logger = logger;

			subSystemExecutors = new List<SubSystemExecutor>();

			isRunning = false;
		}

		internal void Initialize(
			IProtocolGraphConfig config,
			IHandlerRegistry handlerRegistry,
			GlobalGuard globalGuard,
			List<SubSystemExecutor> subSystemExecutors)
		{
			this.config = config ?? throw new ArgumentNullException(nameof(config));

			this.handlerRegistry = handlerRegistry ?? throw new ArgumentNullException(nameof(handlerRegistry));

			this.globalGuard = globalGuard ?? throw new ArgumentNullException(nameof(globalGuard));

			this.subSystemExecutors.AddRange(
				subSystemExecutors ?? throw new ArgumentNullException(nameof(subSystemExecutors)));

			globalGuard.OnStateChanged += (prev, next) =>
			{
				OnGlobalStateChanged?.Invoke(prev, next);
			};

			foreach (var subSys in this.subSystemExecutors)
			{
				subSys.OnStateChanged += (name, prev, next) =>
				{
					OnSubSystemStateChanged?.Invoke(name, prev, next);
				};
			}

			engineContext = new NetworkEngineContext(this);
		}

		public void Start(
			ITransportAdapter transport,
			IProtocolGraphConfig config,
			IHandlerRegistry registry)
		{
			if (isRunning)
			{
				logger?.Prepare<NetworkEngine>(ESeverity.WARNING)
					.Log("NETWORK ENGINE ALREADY RUNNING");

				return;
			}

			this.transport = transport ?? throw new ArgumentNullException(nameof(transport));

			if (this.config == null)
			{
				this.config = config ?? throw new ArgumentNullException(nameof(config));
			}

			if (handlerRegistry == null)
			{
				handlerRegistry = registry ?? throw new ArgumentNullException(nameof(registry));
			}

			packetRouter = new PacketRouter(
				globalGuard,
				subSystemExecutors,
				headerParser,
				engineContext,
				logger);

			isRunning = true;

			logger?.Prepare<NetworkEngine>(ESeverity.INFO)
				.Log(
					$"NETWORK ENGINE STARTED: PROTOCOL '{config.ProtocolName}'");
		}

		public void Stop()
		{
			if (!isRunning)
			{
				return;
			}

			isRunning = false;

			transport?.Stop();

			logger?.Prepare<NetworkEngine>(ESeverity.INFO)
				.Log("NETWORK ENGINE STOPPED");
		}

		public void Poll()
		{
			if (!isRunning)
			{
				return;
			}

			if (transport == null)
			{
				return;
			}

			transport.Poll();

			while (transport.TryDequeueEvent(out var evt))
			{
				switch (evt.Kind)
				{
					case ETransportEventKind.Connected:
					{
						OnConnectionEstablished?.Invoke(evt.ConnectionId);

						logger?.Prepare<NetworkEngine>(ESeverity.INFO)
							.Log(
								$"CONNECTION ESTABLISHED: #{evt.ConnectionId}");

						break;
					}

					case ETransportEventKind.Disconnected:
					{
						OnConnectionLost?.Invoke(evt.ConnectionId, evt.DisconnectReason);

						logger?.Prepare<NetworkEngine>(ESeverity.INFO)
							.Log(
								$"CONNECTION LOST: #{evt.ConnectionId} REASON={evt.DisconnectReason}");

						break;
					}

					case ETransportEventKind.Packet:
					{
						packetRouter.ProcessPacket(
							evt.ConnectionId,
							evt.Payload.Span);

						break;
					}

					case ETransportEventKind.LatencyUpdated:
					{
						break;
					}

					case ETransportEventKind.Error:
					{
						logger?.Prepare<NetworkEngine>(ESeverity.ERROR)
							.Log(
								$"TRANSPORT ERROR ON CONNECTION #{evt.ConnectionId}");

						break;
					}
				}
			}
		}

		public void NotifySubSystemStateChanged(string subsystemName, string previousState, string newState)
		{
			OnSubSystemStateChanged?.Invoke(subsystemName, previousState, newState);
		}

		public void Dispose()
		{
			Stop();

			subSystemExecutors.Clear();
		}

		private class NetworkEngineContext : INetworkEngineContext
		{
			private readonly NetworkEngine engine;

			public string GlobalState => engine.globalGuard?.CurrentState;

			public IHandlerRegistry HandlerRegistry => engine.handlerRegistry;

			public NetworkEngineContext(NetworkEngine engine)
			{
				this.engine = engine;
			}

			public void TransitionGlobalState(string newGlobalState)
			{
				engine.globalGuard?.TransitionTo(newGlobalState);
			}

			public ISubSystemGetContext GetSubSystem(string subSystemName)
			{
				foreach (var subSystem in engine.subSystemExecutors)
				{
					if (subSystem.Name == subSystemName)
					{
						return subSystem;
					}
				}

				return null;
			}

			public void Send(int connectionId, ReadOnlySpan<byte> payload, EDeliveryIntent intent)
			{
				engine.transport?.Send(connectionId, payload, intent);
			}

			public void Broadcast(ReadOnlySpan<byte> payload, EDeliveryIntent intent)
			{
				engine.transport?.Broadcast(payload, intent);
			}
		}
	}
}
