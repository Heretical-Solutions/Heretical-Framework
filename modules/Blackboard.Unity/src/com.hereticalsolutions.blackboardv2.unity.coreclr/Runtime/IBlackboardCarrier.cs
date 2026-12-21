using System;

using UnityEngine;

namespace HereticalSolutions.Blackboard.Unity
{
	/// <summary>
	/// Implemented by components that own a blackboard.
	/// </summary>
	public interface IBlackboardCarrier
	{
		BlackboardBehaviour BlackboardBehaviour { get; }
	}

	/// <summary>
	/// Implemented by components whose blackboard mirrors a referenced
	/// carrier's board (e.g. a weapon mirroring its wielder). Consumers
	/// react to <see cref="OnReferenceChanged"/> to share or withdraw data.
	/// </summary>
	public interface IBlackboardCarrierReference
		: IBlackboardCarrier
	{
		IBlackboardCarrier ReferencedCarrier { get; }

		event Action<IBlackboardCarrierReference> OnReferenceChanged;
	}
}
