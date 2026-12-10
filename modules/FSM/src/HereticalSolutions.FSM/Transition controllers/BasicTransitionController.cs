using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Delegates;

namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Default implementation of <see cref="IFSMTransitionController{TBaseState}"/>.
	/// Calls the state's EnterState/ExitState directly and reports progress
	/// 0/1 on the request's <see cref="IProgress{STransitionProgress}"/> if
	/// non-null.
	/// </summary>
	/// <typeparam name="TBaseState">
	/// The base state type. Must implement <see cref="IFSMState"/>.
	/// </typeparam>
	public class BasicTransitionController<TBaseState>
		: IFSMTransitionController<TBaseState>
		where TBaseState : IFSMState
	{
		#region IFSMTransitionController

		public async ValueTask EnterState(
			TBaseState state,
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			request?.Progress?.Report(
				new STransitionProgress(
					ETransitionPhase.ENTER,
					0f));

			await state.EnterState(
				previousState,
				request,
				ctx);

			request?.Progress?.Report(
				new STransitionProgress(
					ETransitionPhase.ENTER,
					1f));

			if (request != null)
			{
				var publisher = request.OnNextStateEntered
					as IPublisherSingleArg<TBaseState>;

				publisher?.Publish(state);
			}
		}

		public async ValueTask ExitState(
			TBaseState state,
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			request?.Progress?.Report(
				new STransitionProgress(
					ETransitionPhase.EXIT,
					0f));

			await state.ExitState(
				nextState,
				request,
				ctx);

			request?.Progress?.Report(
				new STransitionProgress(
					ETransitionPhase.EXIT,
					1f));

			if (request != null)
			{
				var publisher = request.OnPreviousStateExited
					as IPublisherSingleArg<TBaseState>;

				publisher?.Publish(state);
			}
		}

		#endregion
	}
}
