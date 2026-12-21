using System;
using System.Collections.Generic;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM;
using HereticalSolutions.Logging;
using HereticalSolutions.Networking.Extensions;

namespace HereticalSolutions.Networking.Core
{
	public class SubSystemExecutor : ISubSystemGetContext
	{
		private readonly string name;

		private readonly IFSMStateMachine<string, NamedStateBase> stateMachine;

		private readonly AsyncExecutionContext asyncContext;

		private readonly Dictionary<string, string> handlerMap;

		private readonly Dictionary<string, string> nextStateMap;

		private readonly IHandlerRegistry handlerRegistry;

		private readonly ILogger logger;

		public string Name => name;

		public string CurrentState => stateMachine.GetCurrentStateName();

		public event Action<string, string, string> OnStateChanged;

		public SubSystemExecutor(
			string name,
			IFSMStateMachine<string, NamedStateBase> stateMachine,
			IHandlerRegistry handlerRegistry,
			ILogger logger = null)
		{
			if (string.IsNullOrEmpty(name))
			{
				throw new ArgumentNullException(nameof(name));
			}

			this.name = name;

			this.stateMachine = stateMachine ?? throw new ArgumentNullException(nameof(stateMachine));

			this.handlerRegistry = handlerRegistry ?? throw new ArgumentNullException(nameof(handlerRegistry));

			this.logger = logger;

			asyncContext = new AsyncExecutionContext();

			handlerMap = new Dictionary<string, string>();

			nextStateMap = new Dictionary<string, string>();
		}

		public void RegisterRoutingRule(string packetId, string handlerName, string nextState = null)
		{
			if (string.IsNullOrEmpty(packetId))
			{
				throw new ArgumentNullException(nameof(packetId));
			}

			if (string.IsNullOrEmpty(handlerName))
			{
				throw new ArgumentNullException(nameof(handlerName));
			}

			if (!handlerRegistry.IsRegistered(handlerName))
			{
				logger?.Prepare<SubSystemExecutor>(ESeverity.WARNING)
					.Log(
						$"SUBSYSTEM '{name}': HANDLER '{handlerName}' FOR PACKET '{packetId}' IS NOT REGISTERED IN HANDLER REGISTRY");
			}

			handlerMap[packetId] = handlerName;

			if (!string.IsNullOrEmpty(nextState))
			{
				nextStateMap[packetId] = nextState;
			}
		}

		public void RegisterRoutingRules(IReadOnlyDictionary<string, IPacketRoutingRule> rules)
		{
			foreach (var kvp in rules)
			{
				RegisterRoutingRule(kvp.Key, kvp.Value.Handler, kvp.Value.NextState);
			}
		}

		public bool CanHandle(string packetId)
		{
			return handlerMap.ContainsKey(packetId);
		}

		public bool TryGetHandler(string packetId, out IPacketHandler handler)
		{
			handler = null;

			if (!handlerMap.TryGetValue(packetId, out var handlerName))
			{
				return false;
			}

			return handlerRegistry.TryGetHandler(handlerName, out handler);
		}

		public void ApplyTransition(string packetId)
		{
			if (!nextStateMap.TryGetValue(packetId, out var nextState))
			{
				return;
			}

			if (string.IsNullOrEmpty(nextState))
			{
				return;
			}

			if (CurrentState == nextState)
			{
				return;
			}

			var targetStateKey = ResolveStateKey(nextState);

			if (targetStateKey == null)
			{
				logger?.Prepare<SubSystemExecutor>(ESeverity.ERROR)
					.Log(
						$"SUBSYSTEM '{name}': CANNOT TRANSITION TO STATE '{nextState}' — STATE TYPE NOT FOUND");

				return;
			}

			var previousState = CurrentState;

			logger?.Prepare<SubSystemExecutor>(ESeverity.INFO)
				.Log(
					$"SUBSYSTEM '{name}': TRANSITION {previousState} -> {nextState}");

			stateMachine.TransitToImmediately(targetStateKey, asyncContext).GetAwaiter().GetResult();

			OnStateChanged?.Invoke(name, previousState, nextState);
		}

		public void TransitionTo(string newState)
		{
			if (string.IsNullOrEmpty(newState))
			{
				return;
			}

			if (CurrentState == newState)
			{
				return;
			}

			var targetStateKey = ResolveStateKey(newState);

			if (targetStateKey == null)
			{
				logger?.Prepare<SubSystemExecutor>(ESeverity.ERROR)
					.Log(
						$"SUBSYSTEM '{name}': CANNOT TRANSITION TO STATE '{newState}' — STATE TYPE NOT FOUND");

				return;
			}

			var previousState = CurrentState;

			stateMachine.TransitToImmediately(targetStateKey, asyncContext).GetAwaiter().GetResult();

			OnStateChanged?.Invoke(name, previousState, newState);
		}

		public void Dispose()
		{
			handlerMap.Clear();
			nextStateMap.Clear();
		}

		private string ResolveStateKey(string stateName)
		{
			foreach (var stateKey in stateMachine.AllStateKeys)
			{
				var state = stateMachine.GetState(stateKey);

				if (state is NamedStateBase named && named.Name == stateName)
				{
					return stateKey;
				}
			}

			return null;
		}
	}
}