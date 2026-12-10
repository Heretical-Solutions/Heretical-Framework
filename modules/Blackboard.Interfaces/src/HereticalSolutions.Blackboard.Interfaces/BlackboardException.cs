using System;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Thrown for all blackboard misuse: unknown keys, type mismatches,
	/// missing comparers, key registry collisions.
	/// Carries the key name and operation for diagnostics without requiring
	/// a logging dependency in the core.
	/// </summary>
	public class BlackboardException
		: Exception
	{
		public BlackboardException(
			string keyName,
			string operation,
			string message)
			: base($"[{operation}] key '{keyName}': {message}")
		{
			KeyName = keyName;

			Operation = operation;
		}

		public string KeyName { get; }

		public string Operation { get; }
	}
}
