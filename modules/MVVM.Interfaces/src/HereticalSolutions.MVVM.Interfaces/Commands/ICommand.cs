using System;

namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// A parameterless command exposed by a view model and invoked by views.
	/// <see cref="CanExecute"/> drives the enabled/interactable state of the
	/// bound control; <see cref="CanExecuteChanged"/> signals that the result
	/// of <see cref="CanExecute"/> may have changed.
	/// </summary>
	public interface ICommand
	{
		/// <summary>
		/// Whether the command can currently be executed.
		/// </summary>
		bool CanExecute();

		/// <summary>
		/// Raised when the result of <see cref="CanExecute"/> may have changed.
		/// </summary>
		event Action CanExecuteChanged;

		/// <summary>
		/// Executes the command. Implementations should no-op when
		/// <see cref="CanExecute"/> is false.
		/// </summary>
		void Execute();
	}

	/// <summary>
	/// A command with a typed argument. No array allocations, no boxing.
	/// </summary>
	/// <typeparam name="T">The type of the command argument.</typeparam>
	public interface ICommand<T>
	{
		/// <summary>
		/// Whether the command can currently be executed with the argument.
		/// </summary>
		bool CanExecute(
			T argument);

		/// <summary>
		/// Raised when the result of <see cref="CanExecute"/> may have changed.
		/// </summary>
		event Action CanExecuteChanged;

		/// <summary>
		/// Executes the command with the given argument.
		/// </summary>
		void Execute(
			T argument);
	}
}
