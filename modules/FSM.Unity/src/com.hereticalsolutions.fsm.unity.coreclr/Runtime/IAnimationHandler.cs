using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.FSM.Unity
{
	/// <summary>
	/// Plays an animation asynchronously. Implementations wrap different
	/// animation systems (Animator, Playables, custom).
	/// </summary>
	public interface IAnimationHandler
	{
		/// <summary>
		/// Plays the animation and completes when the animation finishes.
		/// </summary>
		/// <param name="ctx">Async execution context with cancellation.</param>
		ValueTask Play(AsyncExecutionContext ctx);
	}
}
