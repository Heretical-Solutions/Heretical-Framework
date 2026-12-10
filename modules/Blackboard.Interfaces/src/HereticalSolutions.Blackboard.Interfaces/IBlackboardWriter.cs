using System;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Write surface of a blackboard. Kept separate from
	/// <see cref="IBlackboard"/> so consumers can receive a read-only view.
	/// </summary>
	public interface IBlackboardWriter
	{
		void Set<T>(BlackboardKey<T> key, T value);

		/// <summary>
		/// Untyped write used by serialization/restore paths. The value
		/// must be assignable to <see cref="IBlackboardKey.ValueType"/>.
		/// </summary>
		void SetObject(IBlackboardKey key, object value);

		/// <summary>
		/// Writes a pre-built value container. The container's
		/// <see cref="IBlackboardValue.ValueType"/> must equal the key's
		/// value type.
		/// </summary>
		void SetValue(IBlackboardKey key, IBlackboardValue value);

		bool Remove<T>(BlackboardKey<T> key);

		bool Remove(string keyName);

		void Clear();

		/// <summary>
		/// Suppresses change notifications until the returned handle is
		/// disposed, then fires the accumulated changes.
		/// </summary>
		IDisposable Batch();
	}
}
