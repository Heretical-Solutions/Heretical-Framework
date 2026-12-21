using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.Core
{
	public class GlobalGuard
	{
		/// <summary>
		/// The restrictive guard state: every incoming packet is dropped unless it was
		/// explicitly registered via <see cref="RegisterAllowedPacket"/> (e.g. login/handshake
		/// variants). Every other guard state is permissive and lets all packets through.
		/// See Architecture.md §2.1.
		/// </summary>
		public const string RESTRICTIVE_STATE = "UNAUTHENTICATED";

		private readonly HashSet<string> allowedPacketsByState;

		private readonly Dictionary<string, HashSet<string>> guardTransitionRules;

		private readonly ILogger logger;

		public string CurrentState { get; private set; }

		/// <summary>
		/// True while the guard is in the restrictive state and filters incoming packets.
		/// </summary>
		public bool IsRestrictive =>
			string.Equals(
				CurrentState,
				RESTRICTIVE_STATE,
				StringComparison.OrdinalIgnoreCase);

		public event Action<string, string> OnStateChanged;

		public GlobalGuard(
			string initialState,
			ILogger logger = null)
		{
			if (string.IsNullOrEmpty(initialState))
			{
				throw new ArgumentNullException(nameof(initialState));
			}

			CurrentState = initialState;

			allowedPacketsByState = new HashSet<string>();

			guardTransitionRules = new Dictionary<string, HashSet<string>>();

			this.logger = logger;
		}

		public void RegisterAllowedPacket(string packetId)
		{
			allowedPacketsByState.Add(packetId);
		}

		public void RegisterAllowedPackets(IEnumerable<string> packetIds)
		{
			foreach (var packetId in packetIds)
			{
				allowedPacketsByState.Add(packetId);
			}
		}

		public void RegisterTransitionTrigger(string packetId, string newState)
		{
			if (!guardTransitionRules.TryGetValue(packetId, out var targetStates))
			{
				targetStates = new HashSet<string>();

				guardTransitionRules[packetId] = targetStates;
			}

			targetStates.Add(newState);
		}

		public bool CanProcess(string packetId)
		{
			//Permissive by default: packets flow freely unless the guard
			//is in the restrictive (unauthenticated) state
			if (!IsRestrictive)
			{
				return true;
			}

			return allowedPacketsByState.Contains(packetId);
		}

		public bool TryProcessAndMaybeTransition(string packetId)
		{
			if (!CanProcess(packetId))
			{
				return false;
			}

			if (guardTransitionRules.TryGetValue(packetId, out var targetStates))
			{
				foreach (var newState in targetStates)
				{
					TransitionTo(newState);
				}
			}

			return true;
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

			var previousState = CurrentState;

			CurrentState = newState;

			logger?.Prepare<GlobalGuard>(ESeverity.INFO)
				.Log(
					$"GLOBAL GUARD TRANSITION: {previousState} -> {newState}");

			OnStateChanged?.Invoke(previousState, newState);
		}
	}
}
