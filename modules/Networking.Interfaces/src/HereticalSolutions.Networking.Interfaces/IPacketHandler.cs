using System;

namespace HereticalSolutions.Networking
{
	public interface IPacketHandler
	{
		void Handle(
			int connectionId,
			ReadOnlySpan<byte> payload,
			INetworkEngineContext context);
	}
}
