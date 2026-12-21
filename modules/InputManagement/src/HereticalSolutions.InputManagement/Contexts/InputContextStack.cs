using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// The context stack: priority-ordered layers gating which actions the
	/// manager evaluates. The manager consults <see cref="IsActionEnabled"/>
	/// before evaluating each action; a disabled action short-circuits and
	/// its interaction state resets, so no stale holds survive a context
	/// switch. Deterministic: higher priority wins; equal priorities — last
	/// push wins.
	/// </summary>
	public sealed class InputContextStack
		: IInputContextStack
	{
		private sealed class Entry
		{
			public string ContextId;

			public int Priority;

			public long PushOrder;

			public HashSet<int> EnabledActions;

			public HashSet<int> DisabledActions;

			public bool HasEnableList =>
				EnabledActions != null
				&& EnabledActions.Count > 0;
		}

		private readonly List<Entry> stack;

		private readonly Dictionary<string, Entry> byId;

		private long pushCounter;

		// Maps action handle → enable/disable lists come from profile DTOs;
		// the stack stores them per entry for O(1) gating.

		public InputContextStack()
		{
			stack = new List<Entry>(8);

			byId = new Dictionary<string, Entry>(8);

			pushCounter = 0;
		}

		/// <inheritdoc/>
		public event Action<string> ContextActivated;

		/// <inheritdoc/>
		public event Action<string> ContextDeactivated;

		/// <inheritdoc/>
		public void Push(
			string contextId,
			int priority)
		{
			Push(
				contextId,
				priority,
				null,
				null);
		}

		/// <summary>
		/// Pushes a context with its action gating lists (from the profile).
		/// Re-pushing an active context updates priority and lists.
		/// </summary>
		public void Push(
			string contextId,
			int priority,
			HashSet<int> enabledActions,
			HashSet<int> disabledActions)
		{
			if (contextId == null)
			{
				throw new ArgumentNullException(nameof(contextId));
			}

			if (byId.TryGetValue(contextId, out var existing))
			{
				existing.Priority = priority;

				existing.EnabledActions = enabledActions;

				existing.DisabledActions = disabledActions;

				Resort();

				return;
			}

			var entry = new Entry
			{
				ContextId = contextId,
				Priority = priority,
				PushOrder = pushCounter++,
				EnabledActions = enabledActions,
				DisabledActions = disabledActions,
			};

			stack.Add(entry);

			byId[contextId] = entry;

			Resort();

			ContextActivated?.Invoke(contextId);
		}

		/// <inheritdoc/>
		public void Remove(string contextId)
		{
			if (contextId == null)
			{
				return;
			}

			if (!byId.TryGetValue(contextId, out var entry))
			{
				return;
			}

			stack.Remove(entry);

			byId.Remove(contextId);

			ContextDeactivated?.Invoke(contextId);
		}

		/// <inheritdoc/>
		public bool Contains(string contextId)
		{
			return contextId != null
				&& byId.ContainsKey(contextId);
		}

		/// <inheritdoc/>
		public void Clear()
		{
			if (stack.Count == 0)
			{
				return;
			}

			// Fire deactivations in reverse priority order.

			for (int i = stack.Count - 1; i >= 0; i--)
			{
				ContextDeactivated?.Invoke(stack[i].ContextId);
			}

			stack.Clear();

			byId.Clear();
		}

		/// <inheritdoc/>
		public bool IsActionEnabled(int actionHandle)
		{
			// Walk highest → lowest priority. The first context that
			// mentions the action decides.

			for (int i = 0; i < stack.Count; i++)
			{
				var entry = stack[i];

				if (entry.DisabledActions != null
					&& entry.DisabledActions.Contains(actionHandle))
				{
					return false;
				}

				if (entry.EnabledActions != null
					&& entry.EnabledActions.Contains(actionHandle))
				{
					return true;
				}
			}

			// If any active context has an enable-list, actions NOT in any
			// enable-list are disabled (context restricts the action set).
			// Otherwise everything is enabled.

			bool anyEnableList = false;

			for (int i = 0; i < stack.Count; i++)
			{
				if (stack[i].HasEnableList)
				{
					anyEnableList = true;

					break;
				}
			}

			// When at least one context whitelists actions, unlisted actions
			// are disabled; when no context whitelists, default enabled.

			return !anyEnableList;
		}

		private void Resort()
		{
			// Highest priority first; equal priority → later push first.

			stack.Sort(
				(a, b) =>
				{
					int byPriority = b.Priority.CompareTo(a.Priority);

					return byPriority != 0
						? byPriority
						: b.PushOrder.CompareTo(a.PushOrder);
				});
		}
	}
}
