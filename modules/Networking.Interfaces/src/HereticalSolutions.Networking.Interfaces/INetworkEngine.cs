using System;
using System.Collections.Generic;

namespace HereticalSolutions.Networking
{
	public interface INetworkEngine
	{
		bool IsRunning { get; }

		string GlobalState { get; }

		IReadOnlyList<ISubSystemGetContext> SubSystems { get; }

		void Start(
			ITransportAdapter transport,
			IProtocolGraphConfig config,
			IHandlerRegistry registry);

		void Stop();

		void Poll();

		event Action<string, string> OnGlobalStateChanged;

		event Action<string, string, string> OnSubSystemStateChanged;

		event Action<int> OnConnectionEstablished;

		event Action<int, string> OnConnectionLost;
	}
}
