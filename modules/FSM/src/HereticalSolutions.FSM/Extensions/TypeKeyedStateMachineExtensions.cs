using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.FSM.Extensions
{
	/// <summary>
	/// Convenience extension methods for type-keyed state machines
	/// (<see cref="IFSMStateMachine{TKey, TBaseState}"/> where
	/// <c>TKey</c> is <see cref="Type"/>). These provide generic method sugar for
	/// type-keyed machines.
	/// </summary>
	public static class TypeKeyedStateMachineExtensions
	{
		/// <summary>
		/// Gets a registered state by its concrete type.
		/// Equivalent to <c>GetState(typeof(TState))</c>.
		/// </summary>
		public static TState GetState<TState, TBaseState>(
			this IFSMStateMachine<Type, TBaseState> machine)
			where TState : class, TBaseState
			where TBaseState : IFSMState
		{
			return (TState)machine.GetState(typeof(TState));
		}

		/// <summary>
		/// Fires a registered transition by its event type.
		/// Equivalent to <c>Handle(typeof(TEvent), ...)</c>.
		/// </summary>
		public static ValueTask<bool> Handle<TEvent, TBaseState>(
			this IFSMStateMachine<Type, TBaseState> machine,
			AsyncExecutionContext ctx,
			bool queueIfBusy = true,
			bool processQueueAfter = true)
			where TBaseState : IFSMState
		{
			return machine.Handle(
				typeof(TEvent),
				ctx,
				queueIfBusy,
				processQueueAfter);
		}

		/// <summary>
		/// Transitions directly to the specified state type.
		/// Equivalent to <c>TransitToImmediately(typeof(TState), ...)</c>.
		/// </summary>
		public static ValueTask<bool> TransitToImmediately<TState, TBaseState>(
			this IFSMStateMachine<Type, TBaseState> machine,
			AsyncExecutionContext ctx,
			bool queueIfBusy = true,
			bool processQueueAfter = true)
			where TState : TBaseState
			where TBaseState : IFSMState
		{
			return machine.TransitToImmediately(
				typeof(TState),
				ctx,
				queueIfBusy,
				processQueueAfter);
		}
	}
}
