using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

namespace HereticalSolutions.FSM.Unity
{
	/// <summary>
	/// An <see cref="IFSMTransitionController{TBaseState}"/> that plays
	/// enter/exit animations for states implementing
	/// <see cref="IAnimatedState"/>. Falls back to immediate enter/exit
	/// for non-animated states.
	/// </summary>
	/// <typeparam name="TBaseState">
	/// The base state type. Must implement <see cref="IFSMState"/>.
	/// </typeparam>
	public class AnimatedTransitionController<TBaseState>
		: IFSMTransitionController<TBaseState>
		where TBaseState : IFSMState
	{
		private readonly BasicTransitionController<TBaseState> fallback;

		private readonly ILogger logger;

		public AnimatedTransitionController(
			ILogger logger = null)
		{
			this.fallback = new BasicTransitionController<TBaseState>();

			this.logger = logger;
		}

		#region IFSMTransitionController

		public async ValueTask EnterState(
			TBaseState state,
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			if (state is IAnimatedState animatedState
				&& animatedState.EnterAnimation != null)
			{
				request?.Progress?.Report(
					new STransitionProgress(
						ETransitionPhase.ENTER,
						0f,
						"Playing enter animation..."));

				await animatedState.EnterAnimation.Play(ctx);

				request?.Progress?.Report(
					new STransitionProgress(
						ETransitionPhase.ENTER,
						1f,
						"Enter animation complete"));
			}
			else
			{
				logger?.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log(
						$"STATE {state.GetType().Name} DOES NOT IMPLEMENT " +
						$"{nameof(IAnimatedState)} — FALLING BACK TO IMMEDIATE ENTER");

				await fallback.EnterState(
					state,
					previousState,
					request,
					ctx);
			}
		}

		public async ValueTask ExitState(
			TBaseState state,
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			if (state is IAnimatedState animatedState
				&& animatedState.ExitAnimation != null)
			{
				request?.Progress?.Report(
					new STransitionProgress(
						ETransitionPhase.EXIT,
						0f,
						"Playing exit animation..."));

				await animatedState.ExitAnimation.Play(ctx);

				request?.Progress?.Report(
					new STransitionProgress(
						ETransitionPhase.EXIT,
						1f,
						"Exit animation complete"));
			}
			else
			{
				logger?.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log(
						$"STATE {state.GetType().Name} DOES NOT IMPLEMENT " +
						$"{nameof(IAnimatedState)} — FALLING BACK TO IMMEDIATE EXIT");

				await fallback.ExitState(
					state,
					nextState,
					request,
					ctx);
			}
		}

		#endregion
	}
}
