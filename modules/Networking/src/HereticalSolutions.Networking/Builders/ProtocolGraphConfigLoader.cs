using System;
using System.IO;

using HereticalSolutions.Logging;
using HereticalSolutions.Networking.Protocol;

using Newtonsoft.Json;

namespace HereticalSolutions.Networking.Builders
{
	public static class ProtocolGraphConfigLoader
	{
		public static IProtocolGraphConfig Load(
			string filePath,
			ILogger logger = null)
		{
			if (string.IsNullOrEmpty(filePath))
			{
				throw new ArgumentNullException(nameof(filePath));
			}

			var json = File.ReadAllText(filePath);

			var config = JsonConvert.DeserializeObject<ProtocolGraphConfig>(json);

			if (config == null)
			{
				throw new InvalidOperationException(
					$"FAILED TO DESERIALIZE PROTOCOL CONFIG FROM '{filePath}'");
			}

			logger
				?.Prepare(
					typeof(ProtocolGraphConfigLoader),
					ESeverity.INFO)
				.Log(
					$"LOADED PROTOCOL CONFIG '{config.ProtocolName}' FROM '{filePath}'");

			return config;
		}
	}
}
