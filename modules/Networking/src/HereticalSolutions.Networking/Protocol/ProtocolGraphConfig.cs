using System.Collections.Generic;

using Newtonsoft.Json;

namespace HereticalSolutions.Networking.Protocol
{
	[JsonObject]
	public class ProtocolGraphConfig : IProtocolGraphConfig
	{
		[JsonProperty("ProtocolName")]
		public string ProtocolName { get; set; }

		[JsonProperty("GlobalGuardState")]
		public string GlobalGuardState { get; set; }

		[JsonProperty("SubSystems")]
		public Dictionary<string, SubSystemConfig> SubSystems { get; set; }

		IReadOnlyDictionary<string, ISubSystemProtocolConfig> IProtocolGraphConfig.SubSystems
		{
			get
			{
				var result = new Dictionary<string, ISubSystemProtocolConfig>();

				if (SubSystems != null)
				{
					foreach (var kvp in SubSystems)
						result[kvp.Key] = kvp.Value;
				}

				return result;
			}
		}
	}
}
