using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;

namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// View base with centralized binding glue:
	/// - BindProperty / RequireCommand resolve and subscribe; teardown is
	///   recorded automatically and runs on unbind (reverse order).
	/// - Apply-guard: while uninitialized (Cleanup phase), notifications are
	///   received but not applied; Initialize replays current values. This
	///   keeps the frequent open/close path free of re-wiring.
	/// - Failures log and fail the bind (SetUp returns false); views never
	///   throw for missing keys.
	/// </summary>
	public abstract class BoundView
		: AView,
		  IInitializable,
		  ICleanuppable
	{
		private readonly List<Action> teardownActions =
			new List<Action>();

		private readonly List<Action> replayActions =
			new List<Action>();

		private bool bindFailed;

		private bool applying = true;

		protected BoundView(
			ILogger logger = null)
			: base(logger)
		{
		}

		/// <summary>
		/// Whether change notifications are currently applied to the target.
		/// Controlled by the Initialize/Cleanup lifetime phases.
		/// </summary>
		protected bool IsApplying => applying;

		#region AView

		protected override bool OnBind()
		{
			bindFailed = false;

			teardownActions.Clear();

			replayActions.Clear();

			bool result = BindTargets();

			return result && !bindFailed;
		}

		protected override void OnUnbind()
		{
			for (int i = teardownActions.Count - 1; i >= 0; i--)
			{
				teardownActions[i]();
			}

			teardownActions.Clear();

			replayActions.Clear();

			UnbindTargets();
		}

		#endregion

		#region IInitializable

		public bool Initialize()
		{
			if (applying)
			{
				return true;
			}

			applying = true;

			foreach (var replay in replayActions)
			{
				replay();
			}

			return true;
		}

		#endregion

		#region ICleanuppable

		public void Cleanup()
		{
			applying = false;
		}

		#endregion

		/// <summary>
		/// Concrete views bind their targets here using
		/// <see cref="BindProperty{T}"/> and the frontend command-binding
		/// extensions.
		/// </summary>
		protected abstract bool BindTargets();

		/// <summary>
		/// Optional additional unbind logic for concrete views. Recorded
		/// teardown actions run first; override only for logic that cannot be
		/// expressed as a recorded action.
		/// </summary>
		protected virtual void UnbindTargets()
		{
		}

		#region Binding glue

		/// <summary>
		/// Resolves a required observable property. On failure logs an error
		/// and marks the bind as failed (SetUp will return false).
		/// Public so frontend binding extensions can resolve properties.
		/// </summary>
		public IObservableProperty<T> RequireProperty<T>(
			string key)
		{
			if (!ViewModel.TryGetObservable<T>(
				key,
				out var property))
			{
				Logger?.LogError(
					$"[BoundView] COULD NOT OBTAIN PROPERTY \"{key}\" FROM VIEWMODEL \"{ViewModel.GetType().Name}\" IN VIEW {GetType().Name}");

				bindFailed = true;

				return null;
			}

			return property;
		}

		/// <summary>
		/// Resolves a required parameterless command. On failure logs an
		/// error and marks the bind as failed.
		/// Public so frontend binding extensions can resolve commands.
		/// </summary>
		public ICommand RequireCommand(
			string key)
		{
			if (!ViewModel.TryGetCommand(
				key,
				out var command))
			{
				Logger?.LogError(
					$"[BoundView] COULD NOT OBTAIN COMMAND \"{key}\" FROM VIEWMODEL \"{ViewModel.GetType().Name}\" IN VIEW {GetType().Name}");

				bindFailed = true;

				return null;
			}

			return command;
		}

		/// <summary>
		/// Resolves a required typed command. On failure logs an error and
		/// marks the bind as failed.
		/// </summary>
		protected ICommand<T> RequireCommand<T>(
			string key)
		{
			if (!ViewModel.TryGetCommand<T>(
				key,
				out var command))
			{
				Logger?.LogError(
					$"[BoundView] COULD NOT OBTAIN TYPED COMMAND \"{key}\" FROM VIEWMODEL \"{ViewModel.GetType().Name}\" IN VIEW {GetType().Name}");

				bindFailed = true;

				return null;
			}

			return command;
		}

		/// <summary>
		/// Subscribes a handler to a property. The handler is guarded by the
		/// Initialize/Cleanup phases and replayed with the current value
		/// immediately (and on every Initialize). Unsubscribing on unbind is
		/// automatic.
		/// </summary>
		protected void BindProperty<T>(
			string key,
			Action<T> onChanged)
		{
			var property = RequireProperty<T>(key);

			if (property == null)
			{
				return;
			}

			Action<T> guardedHandler = newValue =>
			{
				if (applying)
				{
					onChanged(newValue);
				}
			};

			property.Subscribe(guardedHandler);

			teardownActions.Add(
				() => property.Unsubscribe(guardedHandler));

			replayActions.Add(
				() => guardedHandler(property.Value));

			// Replay current value on bind.
			guardedHandler(property.Value);
		}

		/// <summary>
		/// Registers a platform-specific teardown action (e.g. removing a UI
		/// event listener). Runs on unbind, after recorded unsubscriptions.
		/// Public so frontend binding extensions can register their teardown.
		/// </summary>
		public void OnUnbindPlatform(
			Action teardown)
		{
			teardownActions.Add(teardown);
		}

		/// <summary>
		/// Registers a platform-specific replay action (e.g. re-applying a
		/// command's CanExecute state). Runs on every Initialize.
		/// Public so frontend binding extensions can register their replay.
		/// </summary>
		public void OnInitializeReplay(
			Action replay)
		{
			replayActions.Add(replay);
		}

		#endregion
	}
}
