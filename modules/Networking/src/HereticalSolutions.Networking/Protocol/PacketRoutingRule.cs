using Newtonsoft.Json;

namespace HereticalSolutions.Networking.Protocol
{
	[JsonObject]
	public class PacketRoutingRule : IPacketRoutingRule
	{
		[JsonProperty("Handler")]
		public string Handler { get; set; }

		[JsonProperty("NextState", NullValueHandling = NullValueHandling.Ignore)]
		public string NextState { get; set; }

		[JsonProperty("DeliveryIntent", NullValueHandling = NullValueHandling.Ignore)]
		public string DeliveryIntent { get; set; }
	}
}
