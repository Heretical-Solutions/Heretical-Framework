namespace HereticalSolutions.FSM.Unity
{
	/// <summary>
	/// An <see cref="IFSMState"/> that has enter and exit animations.
	/// Used with <see cref="AnimatedTransitionController{TBaseState}"/>.
	/// </summary>
	public interface IAnimatedState
		: IFSMState
	{
		/// <summary>
		/// Animation to play when entering this state.
		/// </summary>
		IAnimationHandler EnterAnimation { get; }

		/// <summary>
		/// Animation to play when exiting this state.
		/// </summary>
		IAnimationHandler ExitAnimation { get; }
	}
}
