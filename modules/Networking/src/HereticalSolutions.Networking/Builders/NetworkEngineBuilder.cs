using System;
using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.FSM;
using HereticalSolutions.FSM.Factories;
using HereticalSolutions.Logging;
using HereticalSolutions.Networking.Core;
using HereticalSolutions.Networking.Extensions;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Networking.Builders
{
	public class NetworkEngineBuilder
	{
		private readonly ILogger logger;

		private readonly IPacketHeaderParser headerParser;

		private IProtocolGraphConfig config;

		private IHandlerRegistry handlerRegistry;

		private readonly Dictionary<string, Type> stateTypeMap;

		private readonly Dictionary<string, Dictionary<string, IPacketRoutingRule>> subsystemRoutingRules;

		public NetworkEngineBuilder(
			IPacketHeaderParser headerParser,
			ILogger logger = null)
		{
			this.headerParser = headerParser ?? throw new ArgumentNullException(nameof(headerParser));

			this.logger = logger;

			stateTypeMap = new Dictionary<string, Type>();

			subsystemRoutingRules = new Dictionary<string, Dictionary<string, IPacketRoutingRule>>();
		}

		public NetworkEngineBuilder WithProtocolConfig(IProtocolGraphConfig config)
		{
			this.config = config ?? throw new ArgumentNullException(nameof(config));

			return this;
		}

		public NetworkEngineBuilder WithHandlerRegistry(IHandlerRegistry registry)
		{
			handlerRegistry = registry ?? throw new ArgumentNullException(nameof(registry));

			return this;
		}

		public NetworkEngineBuilder RegisterStateType(string stateName, Type stateType)
		{
			if (string.IsNullOrEmpty(stateName))
			{
				throw new ArgumentNullException(nameof(stateName));
			}

			if (!typeof(NamedStateBase).IsAssignableFrom(stateType))
			{
				throw new ArgumentException(
					$"STATE TYPE {stateType.Name} MUST INHERIT FROM {nameof(NamedStateBase)}");
			}

			stateTypeMap[stateName] = stateType;

			return this;
		}

		public NetworkEngineBuilder RegisterState(string stateName, NamedStateBase state)
		{
			if (string.IsNullOrEmpty(stateName))
			{
				throw new ArgumentNullException(nameof(stateName));
			}

			if (state == null)
			{
				throw new ArgumentNullException(nameof(state));
			}

			if (state.Name != stateName)
			{
				logger?.Prepare<NetworkEngineBuilder>(ESeverity.WARNING)
					.Log(
						$"STATE NAME MISMATCH: REGISTERING AS '{stateName}' BUT STATE.NAME IS '{state.Name}'");
			}

			stateTypeMap[stateName] = state.GetType();

			return this;
		}

		public INetworkEngine Build()
		{
			if (config == null)
			{
				throw new InvalidOperationException("PROTOCOL CONFIG NOT SET. CALL WithProtocolConfig()");
			}

			if (handlerRegistry == null)
			{
				throw new InvalidOperationException("HANDLER REGISTRY NOT SET. CALL WithHandlerRegistry()");
			}

			ValidateConfiguration();
			CollectRoutingRules();

			var guard = BuildGlobalGuard();
			var subSystems = BuildSubSystems();
			var engine = new NetworkEngine(headerParser, logger);

			engine.Initialize(config, handlerRegistry, guard, subSystems);

			return engine;
		}

		private void ValidateConfiguration()
		{
			if (string.IsNullOrEmpty(config.ProtocolName))
			{
				throw new InvalidOperationException("PROTOCOL NAME IS MISSING");
			}

			if (string.IsNullOrEmpty(config.GlobalGuardState))
			{
				throw new InvalidOperationException("GLOBAL GUARD STATE IS MISSING");
			}

			if (config.SubSystems == null || config.SubSystems.Count == 0)
			{
				throw new InvalidOperationException("NO SUBSYSTEMS DEFINED IN PROTOCOL CONFIG");
			}

			foreach (var subKvp in config.SubSystems)
			{
				var subName = subKvp.Key;
				var subConfig = subKvp.Value;

				if (string.IsNullOrEmpty(subConfig.InitialState))
				{
					throw new InvalidOperationException(
						$"SUBSYSTEM '{subName}': INITIAL STATE IS MISSING");
				}

				if (!stateTypeMap.ContainsKey(subConfig.InitialState))
				{
					throw new InvalidOperationException(
						$"SUBSYSTEM '{subName}': INITIAL STATE '{subConfig.InitialState}' IS NOT REGISTERED");
				}

				if (subConfig.States == null || subConfig.States.Count == 0)
				{
					throw new InvalidOperationException(
						$"SUBSYSTEM '{subName}': NO STATES DEFINED");
				}

				foreach (var stateKvp in subConfig.States)
				{
					var stateName = stateKvp.Key;

					if (!stateTypeMap.ContainsKey(stateName))
					{
						throw new InvalidOperationException(
							$"SUBSYSTEM '{subName}': STATE '{stateName}' IS NOT REGISTERED");
					}

					var allowedPackets = stateKvp.Value.AllowedPackets;

					if (allowedPackets != null)
					{
						foreach (var packetKvp in allowedPackets)
						{
							var handlerName = packetKvp.Value.Handler;

							if (!handlerRegistry.IsRegistered(handlerName))
							{
								logger?.Prepare<NetworkEngineBuilder>(ESeverity.WARNING)
									.Log(
										$"SUBSYSTEM '{subName}': HANDLER '{handlerName}' FOR PACKET '{packetKvp.Key}' IS NOT IN REGISTRY");
							}

							var nextState = packetKvp.Value.NextState;

							if (!string.IsNullOrEmpty(nextState) && !stateTypeMap.ContainsKey(nextState))
							{
								throw new InvalidOperationException(
									$"SUBSYSTEM '{subName}': PACKET '{packetKvp.Key}' REFERENCES NON-EXISTENT NEXT STATE '{nextState}'");
							}
						}
					}
				}
			}
		}

		private void CollectRoutingRules()
		{
			subsystemRoutingRules.Clear();

			foreach (var subKvp in config.SubSystems)
			{
				var subName = subKvp.Key;
				var subConfig = subKvp.Value;

				var routingRules = new Dictionary<string, IPacketRoutingRule>();

				foreach (var stateKvp in subConfig.States)
				{
					var allowedPackets = stateKvp.Value.AllowedPackets;

					if (allowedPackets == null)
					{
						continue;
					}

					foreach (var packetKvp in allowedPackets)
					{
						if (!routingRules.ContainsKey(packetKvp.Key))
						{
							routingRules[packetKvp.Key] = packetKvp.Value;
						}
					}
				}

				subsystemRoutingRules[subName] = routingRules;
			}
		}

		private GlobalGuard BuildGlobalGuard()
		{
			var guard = new GlobalGuard(config.GlobalGuardState, logger);

			return guard;
		}

		private List<SubSystemExecutor> BuildSubSystems()
		{
			var subSystems = new List<SubSystemExecutor>();

			var fsmFactory = new FSMFactory(
				new PublisherFactory(
					new PoolCoreFactory(),
					new NonAllocBagFactory(),
					null));

			foreach (var subKvp in config.SubSystems)
			{
				var subName = subKvp.Key;
				var subConfig = subKvp.Value;

				var stateMachine = BuildStateMachine(subConfig, fsmFactory);

				var executor = new SubSystemExecutor(
					subName,
					stateMachine,
					handlerRegistry,
					logger);

				if (subsystemRoutingRules.TryGetValue(subName, out var rules))
				{
					executor.RegisterRoutingRules(rules);
				}

				subSystems.Add(executor);
			}

			return subSystems;
		}

		private IFSMStateMachine<string, NamedStateBase> BuildStateMachine(
			ISubSystemProtocolConfig subConfig,
			FSMFactory fsmFactory)
		{
			var subsystemStateInstances = new Dictionary<string, NamedStateBase>();

			foreach (var stateKvp in subConfig.States)
			{
				var stateName = stateKvp.Key;

				if (!stateTypeMap.TryGetValue(stateName, out var stateType))
				{
					throw new InvalidOperationException(
						$"STATE TYPE '{stateName}' NOT FOUND");
				}

				var state = (NamedStateBase)Activator.CreateInstance(stateType);

				subsystemStateInstances[stateName] = state;
			}

			var builder = fsmFactory
				.CreateBuilder<string, NamedStateBase>();

			foreach (var kvp in subsystemStateInstances)
			{
				builder.AddState(kvp.Key, kvp.Value);
			}

			var initialState = subConfig.InitialState;

			builder.SetInitialState(initialState);

			return builder.Build();
		}
	}
}