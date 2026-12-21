using System.Collections.Generic;

using Newtonsoft.Json;

namespace HereticalSolutions.Networking.Protocol
{
	[JsonObject]
	public class SubSystemConfig : ISubSystemProtocolConfig
	{
		[JsonProperty("InitialState")]
		public string InitialState { get; set; }

		[JsonProperty("States")]
		public Dictionary<string, StateConfig> States { get; set; }

		IReadOnlyDictionary<string, IStateProtocolConfig> ISubSystemProtocolConfig.States
		{
			get
			{
				var result = new Dictionary<string, IStateProtocolConfig>();

				if (States != null)
				{
					foreach (var kvp in States)
						result[kvp.Key] = kvp.Value;
				}

				return result;
			}
		}
	}
}
