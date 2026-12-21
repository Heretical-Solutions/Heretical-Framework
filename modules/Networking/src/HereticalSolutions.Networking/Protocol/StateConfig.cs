using System.Collections.Generic;

using Newtonsoft.Json;

namespace HereticalSolutions.Networking.Protocol
{
	[JsonObject]
	public class StateConfig : IStateProtocolConfig
	{
		[JsonProperty("AllowedPackets")]
		public Dictionary<string, PacketRoutingRule> AllowedPackets { get; set; }

		IReadOnlyDictionary<string, IPacketRoutingRule> IStateProtocolConfig.AllowedPackets
		{
			get
			{
				var result = new Dictionary<string, IPacketRoutingRule>();

				if (AllowedPackets != null)
				{
					foreach (var kvp in AllowedPackets)
						result[kvp.Key] = kvp.Value;
				}

				return result;
			}
		}
	}
}
