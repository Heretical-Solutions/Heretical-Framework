using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;

namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// Base view model: string-keyed catalogues of observable properties and
	/// commands. All retrieval is Try-based and never throws on a missing key
	/// or a type mismatch. Cleanup() disposes all published observables and
	/// clears the catalogues.
	/// Keys should be exposed as public const string fields on the concrete
	/// subclass.
	/// </summary>
	public abstract class AViewModel
		: IViewModel,
		  IContainsLifetime,
		  ICleanuppable
	{
		protected readonly Dictionary<string, object> Observables =
			new Dictionary<string, object>();

		protected readonly Dictionary<string, ICommand> Commands =
			new Dictionary<string, ICommand>();

		protected readonly Dictionary<string, object> TypedCommands =
			new Dictionary<string, object>();

		protected readonly ILogger Logger;

		protected AViewModel(
			ILogger logger = null)
		{
			Logger = logger;
		}

		#region IContainsLifetime

		public ILifetimeable Lifetime { get; set; }

		#endregion

		#region ICleanuppable

		public virtual void Cleanup()
		{
			foreach (var observable in Observables.Values)
			{
				(observable as IDisposable)?.Dispose();
			}

			Observables.Clear();

			Commands.Clear();

			TypedCommands.Clear();
		}

		#endregion

		#region IViewModel

		public bool TryGetObservable<T>(
			string key,
			out IObservableProperty<T> observable)
		{
			if (Observables.TryGetValue(
				key,
				out object output))
			{
				observable = output as IObservableProperty<T>;

				return observable != null;
			}

			observable = null;

			return false;
		}

		public bool TryGetCommand(
			string key,
			out ICommand command)
		{
			return Commands.TryGetValue(
				key,
				out command);
		}

		public bool TryGetCommand<T>(
			string key,
			out ICommand<T> command)
		{
			if (TypedCommands.TryGetValue(
				key,
				out object output))
			{
				command = output as ICommand<T>;

				return command != null;
			}

			command = null;

			return false;
		}

		#endregion

		#region Publish

		protected void PublishObservable<T>(
			string key,
			IObservableProperty<T> observable)
		{
			if (Observables.ContainsKey(key))
			{
				Logger?.LogError(
					$"[AViewModel] DUPLICATE OBSERVABLE KEY \"{key}\" IN VIEWMODEL {GetType().Name}");

				throw new ArgumentException(
					$"Duplicate observable key \"{key}\"",
					nameof(key));
			}

			Observables.Add(
				key,
				observable);
		}

		protected void PublishCommand(
			string key,
			ICommand command)
		{
			if (Commands.ContainsKey(key))
			{
				Logger?.LogError(
					$"[AViewModel] DUPLICATE COMMAND KEY \"{key}\" IN VIEWMODEL {GetType().Name}");

				throw new ArgumentException(
					$"Duplicate command key \"{key}\"",
					nameof(key));
			}

			Commands.Add(
				key,
				command);
		}

		protected void PublishCommand<T>(
			string key,
			ICommand<T> command)
		{
			if (TypedCommands.ContainsKey(key))
			{
				Logger?.LogError(
					$"[AViewModel] DUPLICATE TYPED COMMAND KEY \"{key}\" IN VIEWMODEL {GetType().Name}");

				throw new ArgumentException(
					$"Duplicate typed command key \"{key}\"",
					nameof(key));
			}

			TypedCommands.Add(
				key,
				command);
		}

		#endregion

		protected void TryPollObservable<T>(
			IObservableProperty<T> observableProperty)
		{
			observableProperty?.PollValue();
		}
	}
}
