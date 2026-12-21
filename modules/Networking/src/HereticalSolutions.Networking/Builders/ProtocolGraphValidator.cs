using System.Collections.Generic;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.Builders
{
	public static class ProtocolGraphValidator
	{
		public class ValidationResult
		{
			public bool IsValid => Errors.Count == 0;

			public List<string> Errors { get; } = new List<string>();

			public List<string> Warnings { get; } = new List<string>();
		}

		public static ValidationResult Validate(
			IProtocolGraphConfig config,
			IHandlerRegistry handlerRegistry,
			ILogger logger = null)
		{
			var result = new ValidationResult();

			if (config == null)
			{
				result.Errors.Add("PROTOCOL CONFIG IS NULL");

				return result;
			}

			if (string.IsNullOrEmpty(config.ProtocolName))
			{
				result.Errors.Add("PROTOCOL NAME IS MISSING");
			}

			if (string.IsNullOrEmpty(config.GlobalGuardState))
			{
				result.Errors.Add("GLOBAL GUARD STATE IS MISSING");
			}

			if (config.SubSystems == null || config.SubSystems.Count == 0)
			{
				result.Errors.Add("NO SUBSYSTEMS DEFINED");

				return result;
			}

			var allStateNames = new HashSet<string>();
			var allPacketIds = new HashSet<string>();

			foreach (var subKvp in config.SubSystems)
			{
				var subName = subKvp.Key;
				var subConfig = subKvp.Value;

				if (string.IsNullOrEmpty(subConfig.InitialState))
				{
					result.Errors.Add($"SUBSYSTEM '{subName}': INITIAL STATE IS MISSING");
				}

				if (subConfig.States == null || subConfig.States.Count == 0)
				{
					result.Errors.Add($"SUBSYSTEM '{subName}': NO STATES DEFINED");

					continue;
				}

				foreach (var stateKvp in subConfig.States)
				{
					var stateName = stateKvp.Key;

					allStateNames.Add(stateName);

					var allowedPackets = stateKvp.Value.AllowedPackets;

					if (allowedPackets == null)
					{
						continue;
					}

					foreach (var packetKvp in allowedPackets)
					{
						allPacketIds.Add(packetKvp.Key);

						if (string.IsNullOrEmpty(packetKvp.Value.Handler))
						{
							result.Errors.Add(
								$"SUBSYSTEM '{subName}' STATE '{stateName}': PACKET '{packetKvp.Key}' HAS NO HANDLER");
						}
						else if (handlerRegistry != null && !handlerRegistry.IsRegistered(packetKvp.Value.Handler))
						{
							result.Warnings.Add(
								$"SUBSYSTEM '{subName}': HANDLER '{packetKvp.Value.Handler}' FOR PACKET '{packetKvp.Key}' IS NOT REGISTERED");
						}

						var nextState = packetKvp.Value.NextState;

						if (!string.IsNullOrEmpty(nextState) && !allStateNames.Contains(nextState))
						{
							result.Errors.Add(
								$"SUBSYSTEM '{subName}' STATE '{stateName}': PACKET '{packetKvp.Key}' REFERENCES NON-EXISTENT NEXT STATE '{nextState}'");
						}
					}
				}

				if (!string.IsNullOrEmpty(subConfig.InitialState) && !allStateNames.Contains(subConfig.InitialState))
				{
					result.Errors.Add(
						$"SUBSYSTEM '{subName}': INITIAL STATE '{subConfig.InitialState}' IS NOT A DEFINED STATE");
				}
			}

			return result;
		}
	}
}
