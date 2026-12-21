using System;
using System.Collections.Generic;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Action registry, evaluation loop wiring, event dispatch, hot-plug
	/// re-resolution, and the consumer read API.
	/// </summary>
	public sealed partial class InputManager
	{
		private readonly List<RuntimeAction> actions =
			new List<RuntimeAction>(32);

		private readonly Dictionary<string, int> actionHandleById =
			new Dictionary<string, int>(32);

		private readonly List<Action<ActionEvent>> globalSubscribers =
			new List<Action<ActionEvent>>(8);

		private readonly Dictionary<int, List<Action<ActionEvent>>> actionSubscribers =
			new Dictionary<int, List<Action<ActionEvent>>>(32);

		// Live rebinding operations, ticked after the event drain.

		private readonly List<RebindingOperation> rebindingOperations =
			new List<RebindingOperation>(4);

		#region Profile / action registration

		// The DTO the current graph was compiled from, kept so tools can read
		// and edit bindings. RebindAction updates both the DTO and the graph.

		private InputProfileDTO currentProfile;

		/// <summary>
		/// The profile DTO currently loaded (the source of truth for the
		/// binding editor). Null until a profile is loaded.
		/// </summary>
		public InputProfileDTO CurrentProfile => currentProfile;

		/// <summary>
		/// Compiles and loads a profile's actions, replacing the current set.
		/// The profile's context definitions are applied there.
		/// </summary>
		public void LoadProfile(InputProfileDTO profile)
		{
			if (profile == null)
			{
				throw new ArgumentNullException(nameof(profile));
			}

			currentProfile = profile;

			ClearActions();

			var compiled = BindingGraphCompiler.Compile(
				profile,
				deviceRegistry);

			for (int i = 0; i < compiled.Count; i++)
			{
				RegisterCompiledAction(compiled[i]);
			}

			// Apply context definitions after actions are registered
			// (gating lists resolve action handles).

			ApplyContextDefinitions(profile);
		}

		/// <summary>
		/// Recompiles and replaces one action (rebind). Other actions are
		/// untouched.
		/// </summary>
		public void RebindAction(InputActionDTO dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			// Keep the profile DTO in sync so the binding editor and any
			// subsequent save reflect the change.

			if (currentProfile != null)
			{
				var existing = currentProfile.FindAction(dto.ActionId);

				if (existing != null)
				{
					int index = currentProfile.Actions.IndexOf(existing);

					currentProfile.Actions[index] = dto;
				}
				else
				{
					currentProfile.Actions.Add(dto);
				}
			}

			if (actionHandleById.TryGetValue(dto.ActionId, out int handle))
			{
				var replacement = BindingGraphCompiler.CompileAction(
					dto,
					handle);

				replacement.Resolve(deviceRegistry);

				actions[handle] = replacement;

				return;
			}

			var compiled = BindingGraphCompiler.CompileAction(
				dto,
				actions.Count);

			compiled.Resolve(deviceRegistry);

			RegisterCompiledAction(compiled);
		}

		private void RegisterCompiledAction(RuntimeAction action)
		{
			action.Handle = actions.Count;

			actions.Add(action);

			actionHandleById[action.ActionId] = action.Handle;
		}

		/// <summary>Removes all actions and subscriptions.</summary>
		public void ClearActions()
		{
			actions.Clear();

			actionHandleById.Clear();

			actionSubscribers.Clear();
		}

		#endregion

		#region Evaluation wiring

		partial void EvaluateActions(float deltaTime)
		{
			double time = currentTime;

			// Tick rebinding operations after the drain, before
			// action evaluation, so a captured actuation doesn't also fire a
			// gameplay action this same tick.

			TickRebindingOperations(time);

			for (int i = 0; i < actions.Count; i++)
			{
				var action = actions[i];

				// Context gating: the stack decides whether this
				// action evaluates at all. A gated action resets its state so
				// no stale hold survives a context switch.

				bool enabled = action.Enabled
					&& IsActionGated(action.Handle);

				if (!enabled)
				{
					if (action.IsActive)
					{
						action.ResetState();
					}

					continue;
				}

				var phase = ActionEvaluator.Evaluate(
					action,
					time,
					deltaTime);

				if (phase.HasValue)
				{
					Dispatch(new ActionEvent(
						action.Handle,
						phase.Value,
						action.Value,
						action.DeviceHandle,
						time));
				}
			}
		}

		partial void OnDeviceConnected(IInputDevice device)
		{
			// Hot-plug: re-resolve class-scoped and unscoped bindings so a
			// newly connected device can drive them.

			for (int i = 0; i < actions.Count; i++)
			{
				actions[i].Resolve(deviceRegistry);
			}
		}

		partial void OnDeviceDisconnected(IInputDevice device)
		{
			// Zero the device's contribution and reset in-flight state that
			// depended on it.

			for (int i = 0; i < actions.Count; i++)
			{
				actions[i].UnresolveIfBoundTo(device);
			}
		}

		private void TickRebindingOperations(double time)
		{
			for (int i = rebindingOperations.Count - 1; i >= 0; i--)
			{
				if (!rebindingOperations[i].Tick(time))
				{
					rebindingOperations.RemoveAt(i);
				}
			}
		}

		#endregion

		#region Dispatch

		private void Dispatch(in ActionEvent actionEvent)
		{
			// Binding-driven contexts react to the transition first, so a
			// context pushed here takes effect from the next tick.

			ApplyBindingDrivenContexts(actionEvent);

			for (int i = 0; i < globalSubscribers.Count; i++)
			{
				globalSubscribers[i](actionEvent);
			}

			if (actionSubscribers.TryGetValue(
				actionEvent.ActionHandle,
				out var subscribers))
			{
				for (int i = 0; i < subscribers.Count; i++)
				{
					subscribers[i](actionEvent);
				}
			}
		}

		#endregion

		#region IInputActionMap

		/// <inheritdoc/>
		public int GetActionHandle(string actionId)
		{
			if (actionId == null)
			{
				return -1;
			}

			return actionHandleById.TryGetValue(actionId, out int handle)
				? handle
				: -1;
		}

		/// <inheritdoc/>
		public string GetActionId(int actionHandle)
		{
			return (uint)actionHandle < (uint)actions.Count
				? actions[actionHandle].ActionId
				: null;
		}

		/// <inheritdoc/>
		public bool TryGetState(
			int actionHandle,
			out ActionState state)
		{
			if ((uint)actionHandle < (uint)actions.Count)
			{
				state = actions[actionHandle].Snapshot();

				return true;
			}

			state = ActionState.Inactive;

			return false;
		}

		/// <inheritdoc/>
		public bool IsActionActive(int actionHandle)
		{
			return (uint)actionHandle < (uint)actions.Count
				&& actions[actionHandle].IsActive;
		}

		/// <inheritdoc/>
		public InputValue GetActionValue(int actionHandle)
		{
			return (uint)actionHandle < (uint)actions.Count
				? actions[actionHandle].Value
				: InputValue.None;
		}

		/// <inheritdoc/>
		public IDisposable Subscribe(Action<ActionEvent> handler)
		{
			if (handler == null)
			{
				throw new ArgumentNullException(nameof(handler));
			}

			globalSubscribers.Add(handler);

			return new Subscription(() => globalSubscribers.Remove(handler));
		}

		/// <inheritdoc/>
		public IDisposable Subscribe(
			int actionHandle,
			Action<ActionEvent> handler)
		{
			if (handler == null)
			{
				throw new ArgumentNullException(nameof(handler));
			}

			if (!actionSubscribers.TryGetValue(
				actionHandle,
				out var subscribers))
			{
				subscribers = new List<Action<ActionEvent>>(4);

				actionSubscribers[actionHandle] = subscribers;
			}

			subscribers.Add(handler);

			return new Subscription(() => subscribers.Remove(handler));
		}

		/// <inheritdoc/>
		public IRebindingOperation StartRebinding(
			EDeviceClass classFilter,
			float timeoutSeconds)
		{
			var operation = new RebindingOperation(
				deviceRegistry,
				classFilter,
				timeoutSeconds,
				currentTime);

			rebindingOperations.Add(operation);

			return operation;
		}

		private sealed class Subscription
			: IDisposable
		{
			private Action unsubscribe;

			public Subscription(Action unsubscribe)
			{
				this.unsubscribe = unsubscribe;
			}

			public void Dispose()
			{
				var action = unsubscribe;

				unsubscribe = null;

				action?.Invoke();
			}
		}

		#endregion
	}
}
