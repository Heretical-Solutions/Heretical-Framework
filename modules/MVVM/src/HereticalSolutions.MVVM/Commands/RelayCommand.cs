using System;

namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// A parameterless <see cref="ICommand"/> over delegates.
	/// Execute() is a no-op when CanExecute() is false.
	/// </summary>
	public sealed class RelayCommand
		: ICommand
	{
		private readonly Action execute;

		private readonly Func<bool> canExecute;

		public RelayCommand(
			Action execute,
			Func<bool> canExecute = null)
		{
			this.execute = execute ??
				throw new ArgumentNullException(nameof(execute));

			this.canExecute = canExecute;
		}

		#region ICommand

		public event Action CanExecuteChanged;

		public bool CanExecute()
		{
			return canExecute?.Invoke() ?? true;
		}

		public void Execute()
		{
			if (CanExecute())
			{
				execute();
			}
		}

		#endregion

		/// <summary>
		/// Raises <see cref="CanExecuteChanged"/>. Call this whenever state
		/// that <c>canExecute</c> depends on may have changed.
		/// </summary>
		public void RaiseCanExecuteChanged()
		{
			CanExecuteChanged?.Invoke();
		}
	}

	/// <summary>
	/// A typed <see cref="ICommand{T}"/> over delegates.
	/// Execute() is a no-op when CanExecute() is false.
	/// </summary>
	/// <typeparam name="T">The type of the command argument.</typeparam>
	public sealed class RelayCommand<T>
		: ICommand<T>
	{
		private readonly CommandDelegate<T> execute;

		private readonly Func<T, bool> canExecute;

		public RelayCommand(
			CommandDelegate<T> execute,
			Func<T, bool> canExecute = null)
		{
			this.execute = execute ??
				throw new ArgumentNullException(nameof(execute));

			this.canExecute = canExecute;
		}

		#region ICommand

		public event Action CanExecuteChanged;

		public bool CanExecute(
			T argument)
		{
			return canExecute?.Invoke(argument) ?? true;
		}

		public void Execute(
			T argument)
		{
			if (CanExecute(argument))
			{
				execute(argument);
			}
		}

		#endregion

		/// <summary>
		/// Raises <see cref="CanExecuteChanged"/>.
		/// </summary>
		public void RaiseCanExecuteChanged()
		{
			CanExecuteChanged?.Invoke();
		}
	}
}
