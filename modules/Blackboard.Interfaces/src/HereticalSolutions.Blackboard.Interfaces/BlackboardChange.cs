using System;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// What happened to a key in a change notification.
	/// </summary>
	public enum BlackboardChangeKind
	{
		Added,
		Updated,
		Removed,
		Cleared
	}

	/// <summary>
	/// One change event. Carries old/new values as objects (may box value
	/// types) since notifications are not a hot path.
	/// </summary>
	public readonly struct BlackboardChange
	{
		public BlackboardChange(
			IBlackboardKey key,
			BlackboardChangeKind kind,
			object oldValue,
			object newValue)
		{
			Key = key;

			Kind = kind;

			OldValue = oldValue;

			NewValue = newValue;
		}

		public IBlackboardKey Key { get; }

		public BlackboardChangeKind Kind { get; }

		public object OldValue { get; }

		public object NewValue { get; }
	}
}
