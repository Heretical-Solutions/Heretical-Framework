using System;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// The context stack: priority-ordered layers that gate which actions the
	/// manager evaluates. Consulted by the manager before evaluating each
	/// action — a disabled action short-circuits and its interaction state
	/// resets, so no stale holds survive a context switch.
	/// </summary>
	public interface IInputContextStack
	{
		/// <summary>
		/// Pushes (or re-prioritizes) a context. Equal priorities: last push wins.
		/// </summary>
		void Push(
			string contextId,
			int priority);

		/// <summary>Removes a context. No-op when absent.</summary>
		void Remove(string contextId);

		/// <summary>True while the context is on the stack.</summary>
		bool Contains(string contextId);

		/// <summary>Removes every context.</summary>
		void Clear();

		/// <summary>
		/// Whether an action may be evaluated under the current stack.
		/// </summary>
		bool IsActionEnabled(int actionHandle);

		/// <summary>Fired after a context is pushed.</summary>
		event Action<string> ContextActivated;

		/// <summary>Fired after a context is removed.</summary>
		event Action<string> ContextDeactivated;
	}
}
