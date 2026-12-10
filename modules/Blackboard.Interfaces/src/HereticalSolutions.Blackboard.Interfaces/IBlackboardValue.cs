using System;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// A blackboard value. The non-generic surface exists so the runtime
	/// store and the serialization layer can handle values of any type;
	/// typed access goes through <see cref="BlackboardValue{T}"/> which
	/// does not box on reads.
	/// </summary>
	public interface IBlackboardValue
	{
		Type ValueType { get; }

		object GetValueObject();

		void SetValueObject(object value);

		/// <summary>
		/// Deep copy used by snapshots so restoring never aliases live
		/// mutable references stored in the board.
		/// </summary>
		IBlackboardValue Clone();
	}
}
