using HereticalSolutions.Logging;
using HereticalSolutions.Networking.Builders;

namespace HereticalSolutions.Networking.Factories
{
	public static class NetworkEngineFactory
	{
		public static INetworkEngine Build(
			IProtocolGraphConfig config,
			IHandlerRegistry handlerRegistry,
			IPacketHeaderParser headerParser,
			ILogger logger = null)
		{
			var builder = new NetworkEngineBuilder(headerParser, logger);

			return builder
				.WithProtocolConfig(config)
				.WithHandlerRegistry(handlerRegistry)
				.Build();
		}
	}
}
