namespace HereticalSolutions.Networking
{
	public interface IHandlerRegistry
	{
		IPacketHandler GetHandler(string handlerName);

		bool TryGetHandler(string handlerName, out IPacketHandler handler);

		bool IsRegistered(string handlerName);
	}
}
