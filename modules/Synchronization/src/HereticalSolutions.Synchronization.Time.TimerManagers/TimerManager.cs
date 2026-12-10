using System;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;
using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Time.TimerManagers
{
	/// <summary>
	/// <see cref="ITimerManager"/> implementation. Pooled timers attach on start and
	/// detach on both finish and abort, so no subscription is left attached; a single
	/// <see cref="ResetForReuse"/> path serves both allocation and freeing.
	/// </summary>
	public class TimerManager
		: ITimerManager,
		  ICleanuppable,
		  IDisposable
	{
		private readonly string timerManagerID;

		private readonly ITimeUpdater timeUpdater;

		private readonly IPool<IFloatTimer> timerPool;

		private readonly IPool<TimerHandle> handlePool;

		private readonly ILogger logger;

		public TimerManager(
			string timerManagerID,
			ITimeUpdater timeUpdater,
			IPool<IFloatTimer> timerPool,
			IPool<TimerHandle> handlePool,
			ILogger logger)
		{
			this.timerManagerID = timerManagerID;

			this.timeUpdater = timeUpdater;

			this.timerPool = timerPool;

			this.handlePool = handlePool;

			this.logger = logger;
		}

		#region ITimerManager

		public string ID => timerManagerID;

		public ITimeUpdater TimeUpdater => timeUpdater;

		public ITimerHandle AllocateTimer()
		{
			var timer = timerPool.Pop();

			ResetForReuse(
				timer);

			var handle = handlePool.Pop();

			handle.Initialize(
				timer,
				this);

			return handle;
		}

		public void FreeTimer(
			ITimerHandle handle)
		{
			if (handle == null)
			{
				throw new ArgumentNullException(
					nameof(handle),
					logger.TryFormatException(
						GetType(),
						"HANDLE IS NULL"));
			}

			if (handle.Owner != this)
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						"HANDLE BELONGS TO A DIFFERENT TIMER MANAGER"));
			}

			if (!handle.IsValid)
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						"HANDLE IS STALE (ALREADY FREED)"));
			}

			var concreteHandle = (TimerHandle)handle;

			// Detach first — the timer may still be running.
			concreteHandle.EnsureDetached();

			var timer = handle.Timer;

			ResetForReuse(
				timer);

			timerPool.Push(
				timer);

			concreteHandle.Cleanup();

			handlePool.Push(
				concreteHandle);
		}

		#endregion

		/// <summary>
		/// The single reset path for pool reuse: silence all event subscribers,
		/// restore default flags, zero progress, INACTIVE state.
		/// </summary>
		private void ResetForReuse(
			IFloatTimer timer)
		{
			timer.OnStart.UnsubscribeAll();

			timer.OnStartRepeated.UnsubscribeAll();

			timer.OnPause.UnsubscribeAll();

			timer.OnResume.UnsubscribeAll();

			timer.OnFinish.UnsubscribeAll();

			timer.OnFinishRepeated.UnsubscribeAll();

			timer.OnAbort.UnsubscribeAll();

			timer.Accumulate = false;

			timer.Repeat = false;

			timer.FlushTimeElapsedOnRepeat = false;

			timer.FireRepeatCallbackOnFinish = true;

			// Silent reset (no OnAbort publication — pool reuse is bookkeeping).
			timer.Reset();
		}

		#region ICleanUppable

		public void Cleanup()
		{
			if (timeUpdater is ICleanuppable)
			{
				(timeUpdater as ICleanuppable).Cleanup();
			}

			if (timerPool is ICleanuppable)
			{
				// Pool cleanup cascades to the pooled timers.
				(timerPool as ICleanuppable).Cleanup();
			}

			if (handlePool is ICleanuppable)
			{
				(handlePool as ICleanuppable).Cleanup();
			}
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			if (timeUpdater is IDisposable)
			{
				(timeUpdater as IDisposable).Dispose();
			}

			if (timerPool is IDisposable)
			{
				// Pool disposal cascades to the pooled timers.
				(timerPool as IDisposable).Dispose();
			}

			if (handlePool is IDisposable)
			{
				(handlePool as IDisposable).Dispose();
			}
		}

		#endregion
	}
}
