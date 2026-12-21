using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.Core
{
	public class PacketRouter
	{
		private readonly GlobalGuard globalGuard;

		private readonly List<SubSystemExecutor> subSystems;

		private readonly IPacketHeaderParser headerParser;

		private readonly INetworkEngineContext engineContext;

		private readonly ILogger logger;

		public PacketRouter(
			GlobalGuard globalGuard,
			List<SubSystemExecutor> subSystems,
			IPacketHeaderParser headerParser,
			INetworkEngineContext engineContext,
			ILogger logger = null)
		{
			this.globalGuard = globalGuard ?? throw new ArgumentNullException(nameof(globalGuard));

			this.subSystems = subSystems ?? throw new ArgumentNullException(nameof(subSystems));

			this.headerParser = headerParser ?? throw new ArgumentNullException(nameof(headerParser));

			this.engineContext = engineContext ?? throw new ArgumentNullException(nameof(engineContext));

			this.logger = logger;
		}

		public void ProcessPacket(int connectionId, ReadOnlySpan<byte> rawData)
		{
			if (rawData.IsEmpty)
			{
				return;
			}

			if (!headerParser.TryParsePacketId(rawData, out var packetId, out var headerSize))
			{
				logger?.Prepare<PacketRouter>(ESeverity.DEBUG)
					.Log(
						$"DROPPING PACKET FROM {connectionId}: FAILED TO PARSE HEADER");

				return;
			}

			if (!globalGuard.TryProcessAndMaybeTransition(packetId))
			{
				logger?.Prepare<PacketRouter>(ESeverity.DEBUG)
					.Log(
						$"PACKET '{packetId}' FROM {connectionId} DROPPED BY GLOBAL GUARD (STATE={globalGuard.CurrentState})");

				return;
			}

			var payload = rawData.Slice(headerSize);

			for (int i = 0; i < subSystems.Count; i++)
			{
				var subSystem = subSystems[i];

				if (!subSystem.CanHandle(packetId))
				{
					continue;
				}

				if (!subSystem.TryGetHandler(packetId, out var handler))
				{
					logger?.Prepare<PacketRouter>(ESeverity.WARNING)
						.Log(
							$"SUBSYSTEM '{subSystem.Name}': HANDLER FOR PACKET '{packetId}' NOT FOUND");

					continue;
				}

				try
				{
					handler.Handle(connectionId, payload, engineContext);
				}
				catch (Exception ex)
				{
					logger?.Prepare<PacketRouter>(ESeverity.ERROR)
						.Log(
							$"SUBSYSTEM '{subSystem.Name}': HANDLER FOR PACKET '{packetId}' THREW: {ex.Message}");
				}

				subSystem.ApplyTransition(packetId);
			}
		}
	}
}
