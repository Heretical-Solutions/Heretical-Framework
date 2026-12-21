using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

using UnityEngine;
using UnityEngine.SceneManagement;

namespace HereticalSolutions.FSM.Unity
{
	/// <summary>
	/// An <see cref="IFSMState"/> that loads/unloads a Unity scene.
	/// Both enter and exit are async with progress reporting.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <see cref="SceneManager.LoadSceneAsync"/> does not support
	/// cancellation — once started, the load cannot be aborted. The state
	/// checks the cancellation token before starting and after completing.
	/// If cancelled after completion, the scene is immediately unloaded.
	/// </para>
	/// <para>
	/// The scene reference is resolved lazily via
	/// <see cref="SceneManager.GetSceneByName"/> rather than cached at
	/// construction, because the scene may not be loaded when the state
	/// is created.
	/// </para>
	/// </remarks>
	public class SceneState
		: IFSMState
	{
		/// <summary>
		/// The scene name or path used with
		/// <see cref="SceneManager.LoadSceneAsync(string, LoadSceneMode)"/>.
		/// </summary>
		public string SceneID { get; }

		/// <summary>
		/// Whether to call <see cref="SceneManager.SetActiveScene"/> after
		/// loading.
		/// </summary>
		public bool SetAsActiveOnLoad { get; }

		public SceneState(
			string sceneID,
			bool setAsActiveOnLoad = true)
		{
			SceneID = sceneID;

			SetAsActiveOnLoad = setAsActiveOnLoad;
		}

		#region IFSMState

		public virtual IFSMStateMachine ChildMachine => null;

		public async ValueTask EnterState(
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			ctx.CancellationToken.ThrowIfCancellationRequested();

			request?.Progress?.Report(
				new STransitionProgress(
					ETransitionPhase.ENTER,
					0f,
					$"Loading scene '{SceneID}'..."));

			var asyncLoad = SceneManager.LoadSceneAsync(
				SceneID,
				LoadSceneMode.Additive);

			while (!asyncLoad.isDone)
			{
				ctx.CancellationToken.ThrowIfCancellationRequested();

				request?.Progress?.Report(
					new STransitionProgress(
						ETransitionPhase.ENTER,
						asyncLoad.progress,
						$"Loading scene '{SceneID}'..."));

				await Task.Yield();
			}

			request?.Progress?.Report(
				new STransitionProgress(
					ETransitionPhase.ENTER,
					1f,
					$"Scene '{SceneID}' loaded"));

			if (SetAsActiveOnLoad)
			{
				SceneManager.SetActiveScene(
					SceneManager.GetSceneByName(SceneID));
			}

			// If cancelled after load completed, unload immediately
			if (ctx.CancellationToken.IsCancellationRequested)
			{
				SceneManager.UnloadSceneAsync(SceneID);

				ctx.CancellationToken.ThrowIfCancellationRequested();
			}
		}

		public async ValueTask ExitState(
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			request?.Progress?.Report(
				new STransitionProgress(
					ETransitionPhase.EXIT,
					0f,
					$"Unloading scene '{SceneID}'..."));

			var scene = SceneManager.GetSceneByName(SceneID);

			if (scene.isLoaded)
			{
				var asyncUnload = SceneManager.UnloadSceneAsync(SceneID);

				while (!asyncUnload.isDone)
				{
					request?.Progress?.Report(
						new STransitionProgress(
							ETransitionPhase.EXIT,
							asyncUnload.progress,
							$"Unloading scene '{SceneID}'..."));

					await Task.Yield();
				}
			}

			request?.Progress?.Report(
				new STransitionProgress(
					ETransitionPhase.EXIT,
					1f,
					$"Scene '{SceneID}' unloaded"));
		}

		#endregion
	}
}
