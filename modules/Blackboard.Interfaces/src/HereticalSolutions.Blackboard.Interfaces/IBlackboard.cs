using System;
using System.Collections.Generic;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Read surface of a blackboard. Notifications fire per key change;
	/// during a batch (see <c>IBlackboardWriter.Batch</c>) they are
	/// deferred until the batch ends.
	/// </summary>
	public interface IBlackboard
	{
		bool Has<T>(BlackboardKey<T> key);

		bool Has(string keyName);

		T Get<T>(BlackboardKey<T> key);

		bool TryGet<T>(BlackboardKey<T> key, out T value);

		object GetObject(string keyName);

		bool TryGetObject(string keyName, out object value);

		IEnumerable<IBlackboardKey> Keys { get; }

		event Action<BlackboardChange> OnChanged;
	}
}
