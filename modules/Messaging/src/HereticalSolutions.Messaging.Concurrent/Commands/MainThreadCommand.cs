using System;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Messaging.Concurrent
{
	/// <summary>
	/// A unit of work handed off across threads (typically to the main
	/// thread via <see cref="MainThreadCommandDispatcher"/>).
	/// </summary>
	/// <remarks>
	/// Design guarantees:
	/// <list type="bullet">
	/// <item>Fully initialized by both constructors.</item>
	/// <item>Lock-free status: a single <see cref="int"/> mutated via
	/// <see cref="Interlocked"/> — no lock object at all.</item>
	/// <item><see cref="ECommandStatus.FAILED"/> state with the exception
	/// captured on <see cref="Error"/> and propagated to
	/// <see cref="Completion"/> awaiters — a failing delegate never leaves
	/// the command stuck in IN_PROGRESS, and awaiting
	/// <see cref="Completion"/> never spins.</item>
	/// <item><see cref="Completion"/> is a lazily-created
	/// <see cref="TaskCompletionSource{TResult}"/> task — fire-and-forget
	/// commands never pay for a task.</item>
	/// </list>
	/// One-shot: a command executes exactly once; executing twice throws
	/// <see cref="InvalidOperationException"/>. Commands are not recycled.
	/// </remarks>
	public class MainThreadCommand
	{
		private int status;

		private readonly Action delegateToPerform;

		private readonly Func<Task> asyncDelegateToPerform;

		private volatile TaskCompletionSource<object> completionSource;

		private Exception error;

		/// <summary>
		/// Creates a synchronous command.
		/// </summary>
		public MainThreadCommand(
			Action delegateToPerform)
		{
			status = (int)ECommandStatus.QUEUED;

			this.delegateToPerform =
				delegateToPerform
				?? throw new ArgumentNullException(
					nameof(delegateToPerform));

			asyncDelegateToPerform = null;

			Async = false;
		}

		/// <summary>
		/// Creates an asynchronous command.
		/// </summary>
		public MainThreadCommand(
			Func<Task> asyncDelegateToPerform)
		{
			status = (int)ECommandStatus.QUEUED;

			this.asyncDelegateToPerform =
				asyncDelegateToPerform
				?? throw new ArgumentNullException(
					nameof(asyncDelegateToPerform));

			delegateToPerform = null;

			Async = true;
		}

		/// <summary>
		/// Current lifecycle state (lock-free volatile read).
		/// </summary>
		public ECommandStatus Status =>
			(ECommandStatus)Volatile.Read(
				ref status);

		/// <summary>
		/// True for asynchronous commands (execute via
		/// <see cref="ExecuteAsync"/>).
		/// </summary>
		public bool Async { get; }

		/// <summary>
		/// The exception that failed the command, or null. Meaningful after
		/// <see cref="Status"/> reads <see cref="ECommandStatus.FAILED"/>.
		/// </summary>
		public Exception Error => error;

		/// <summary>
		/// Completion task, created lazily on first access
		/// (RunContinuationsAsynchronously). Completes when the command
		/// reaches <see cref="ECommandStatus.DONE"/>; faults with
		/// <see cref="Error"/> on <see cref="ECommandStatus.FAILED"/>.
		/// </summary>
		public Task Completion
		{
			get
			{
				if (completionSource == null)
				{
					var newSource =
						new TaskCompletionSource<object>(
							TaskCreationOptions.RunContinuationsAsynchronously);

					Interlocked.CompareExchange(
						ref completionSource,
						newSource,
						null);

					// The command may have finished before the source was
					// installed — complete it now (the execution path does
					// the same via TrySet, so exactly one wins).
					CompleteSourceIfTerminal();
				}

				return completionSource.Task;
			}
		}

		/// <summary>
		/// Executes a synchronous command on the calling thread.
		/// </summary>
		/// <exception cref="InvalidOperationException">
		/// The command is asynchronous (use <see cref="ExecuteAsync"/>) or
		/// was already executed.
		/// </exception>
		public void Execute()
		{
			if (Async)
			{
				throw new InvalidOperationException(
					"ASYNC COMMAND MUST BE EXECUTED VIA ExecuteAsync");
			}

			TransitionToInProgress();

			try
			{
				delegateToPerform();

				TransitionToTerminal(
					ECommandStatus.DONE,
					null);
			}
			catch (Exception exception)
			{
				TransitionToTerminal(
					ECommandStatus.FAILED,
					exception);

				throw;
			}
		}

		/// <summary>
		/// Executes an asynchronous command. Honors the async tail's
		/// cancellation token (requested cancellation faults the command
		/// with <see cref="OperationCanceledException"/>).
		/// </summary>
		/// <exception cref="InvalidOperationException">
		/// The command is synchronous (use <see cref="Execute"/>) or was
		/// already executed.
		/// </exception>
		public async Task ExecuteAsync(
			AsyncExecutionContext asyncContext)
		{
			if (!Async)
			{
				throw new InvalidOperationException(
					"SYNC COMMAND MUST BE EXECUTED VIA Execute");
			}

			TransitionToInProgress();

			try
			{
				asyncContext
					?.CancellationToken
					.ThrowIfCancellationRequested();

				await asyncDelegateToPerform();

				TransitionToTerminal(
					ECommandStatus.DONE,
					null);
			}
			catch (Exception exception)
			{
				TransitionToTerminal(
					ECommandStatus.FAILED,
					exception);

				throw;
			}
		}

		private void TransitionToInProgress()
		{
			if (Interlocked.CompareExchange(
				ref status,
				(int)ECommandStatus.IN_PROGRESS,
				(int)ECommandStatus.QUEUED)
				!= (int)ECommandStatus.QUEUED)
			{
				throw new InvalidOperationException(
					"COMMAND WAS ALREADY EXECUTED (COMMANDS ARE ONE-SHOT)");
			}
		}

		private void TransitionToTerminal(
			ECommandStatus terminalStatus,
			Exception exception)
		{
			// Error is stored BEFORE the status exchange: a reader that
			// observes the terminal status (volatile read) also observes
			// the error.
			error = exception;

			Interlocked.Exchange(
				ref status,
				(int)terminalStatus);

			CompleteSourceIfTerminal();
		}

		private void CompleteSourceIfTerminal()
		{
			var source = completionSource;

			if (source == null)
			{
				return;
			}

			switch (Status)
			{
				case ECommandStatus.DONE:

					source.TrySetResult(
						null);

					break;

				case ECommandStatus.FAILED:

					source.TrySetException(
						error);

					break;
			}
		}
	}
}
