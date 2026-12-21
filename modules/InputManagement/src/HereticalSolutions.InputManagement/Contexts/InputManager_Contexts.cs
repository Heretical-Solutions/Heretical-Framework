using System.Collections.Generic;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Context stack ownership, context-driven action gating, and
	/// binding-driven contexts (an action's Performed pushes a context,
	/// its Canceled removes it).
	/// </summary>
	public sealed partial class InputManager
	{
		private readonly InputContextStack contextStack =
			new InputContextStack();

		// Context definitions from the loaded profile, keyed by context id.

		private readonly Dictionary<string, InputContextDTO> contextDefinitions =
			new Dictionary<string, InputContextDTO>(8);

		// Binding-driven contexts: action handle → context id to push.

		private readonly Dictionary<int, string> activationActionToContext =
			new Dictionary<int, string>(8);

		/// <summary>The context stack (push/remove contexts by id).</summary>
		public IInputContextStack Contexts => contextStack;

		#region Context setup

		/// <summary>
		/// Applies a profile's context definitions: registers gating lists
		/// and binding-driven context hooks. Called by LoadProfile.
		/// </summary>
		private void ApplyContextDefinitions(InputProfileDTO profile)
		{
			contextDefinitions.Clear();

			activationActionToContext.Clear();

			contextStack.Clear();

			for (int i = 0; i < profile.Contexts.Count; i++)
			{
				var dto = profile.Contexts[i];

				contextDefinitions[dto.ContextId] = dto;

				if (!string.IsNullOrEmpty(dto.ActivationActionId))
				{
					int handle = GetActionHandle(dto.ActivationActionId);

					if (handle >= 0)
					{
						activationActionToContext[handle] = dto.ContextId;
					}
				}
			}
		}

		/// <summary>
		/// Pushes a context by id using its profile definition (priority +
		/// gating lists). Returns false when the context is not defined.
		/// </summary>
		public bool PushContext(string contextId)
		{
			if (!contextDefinitions.TryGetValue(contextId, out var dto))
			{
				return false;
			}

			contextStack.Push(
				contextId,
				dto.Priority,
				ResolveHandles(dto.EnabledActions),
				ResolveHandles(dto.DisabledActions));

			return true;
		}

		/// <summary>Removes a context by id.</summary>
		public void RemoveContext(string contextId)
		{
			contextStack.Remove(contextId);
		}

		private HashSet<int> ResolveHandles(List<string> actionIds)
		{
			if (actionIds == null
				|| actionIds.Count == 0)
			{
				return null;
			}

			var set = new HashSet<int>();

			for (int i = 0; i < actionIds.Count; i++)
			{
				int handle = GetActionHandle(actionIds[i]);

				if (handle >= 0)
				{
					set.Add(handle);
				}
			}

			return set;
		}

		#endregion

		#region Context gating in the evaluation loop

		// Called from EvaluateActions before evaluating each action.

		private bool IsActionGated(int actionHandle)
		{
			// An action that drives a context is always evaluated — otherwise
			// its own context's enable-list would gate it off and it could
			// never release (the context would latch on).

			if (activationActionToContext.ContainsKey(actionHandle))
			{
				return true;
			}

			return contextStack.IsActionEnabled(actionHandle);
		}

		// Binding-driven contexts: an action's phase transitions push/remove
		// its bound context. Called from Dispatch.

		private void ApplyBindingDrivenContexts(in ActionEvent actionEvent)
		{
			if (!activationActionToContext.TryGetValue(
				actionEvent.ActionHandle,
				out var contextId))
			{
				return;
			}

			switch (actionEvent.Phase)
			{
				case EActionPhase.Started:
				case EActionPhase.Performed:
					PushContext(contextId);

					break;

				case EActionPhase.Canceled:
					RemoveContext(contextId);

					break;
			}
		}

		#endregion
	}
}
