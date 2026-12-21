using System;

namespace HereticalSolutions.Networking
{
	public interface INetworkEngineContext
	{
		string GlobalState { get; }

		void TransitionGlobalState(string newGlobalState);

		ISubSystemGetContext GetSubSystem(string subSystemName);

		void Send(int connectionId, ReadOnlySpan<byte> payload, EDeliveryIntent intent);

		void Broadcast(ReadOnlySpan<byte> payload, EDeliveryIntent intent);

		IHandlerRegistry HandlerRegistry { get; }
	}
}
