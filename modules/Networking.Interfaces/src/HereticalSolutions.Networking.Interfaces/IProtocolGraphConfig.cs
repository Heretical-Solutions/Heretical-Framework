using System.Collections.Generic;

namespace HereticalSolutions.Networking
{
	public interface IProtocolGraphConfig
	{
		string ProtocolName { get; }

		string GlobalGuardState { get; }

		IReadOnlyDictionary<string, ISubSystemProtocolConfig> SubSystems { get; }
	}

	public interface ISubSystemProtocolConfig
	{
		string InitialState { get; }

		IReadOnlyDictionary<string, IStateProtocolConfig> States { get; }
	}

	public interface IStateProtocolConfig
	{
		IReadOnlyDictionary<string, IPacketRoutingRule> AllowedPackets { get; }
	}

	public interface IPacketRoutingRule
	{
		string Handler { get; }

		string NextState { get; }

		string DeliveryIntent { get; }
	}
}
