namespace HereticalSolutions.Networking
{
	public interface ITransportConnection
	{
		int ConnectionId { get; }

		string RemoteEndPoint { get; }

		int Latency { get; }
	}
}
