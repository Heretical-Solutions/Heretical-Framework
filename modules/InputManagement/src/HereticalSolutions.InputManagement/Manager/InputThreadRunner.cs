using System;
using System.Collections.Generic;
using System.Threading;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A dedicated input-polling thread. Pumps <see cref="IInputBackend.PollEvents"/>
	/// on every registered backend that reports
	/// <see cref="IInputBackend.SupportsThreadedPolling"/>, at a fixed rate
	/// independent of the frame rate. Backends buffer events into their own
	/// thread-safe queues; the main thread drains them during
	/// <see cref="InputManager.Update"/>. This mirrors Unreal's and Unity's
	/// new-Input-System separate input thread.
	/// </summary>
	public sealed class InputThreadRunner
		: IDisposable
	{
		private readonly List<IInputBackend> threadedBackends;

		private readonly int pollIntervalMs;

		private Thread thread;

		private volatile bool running;

		private volatile bool stopRequested;

		public InputThreadRunner(int pollRateHz = 250)
		{
			threadedBackends = new List<IInputBackend>(4);

			pollIntervalMs = Math.Max(
				1,
				1000 / Math.Max(1, pollRateHz));

			running = false;

			stopRequested = false;
		}

		/// <summary>True while the thread is alive.</summary>
		public bool IsRunning => running;

		/// <summary>
		/// Registers a backend for threaded polling. No-op if the backend does
		/// not support it. Must be called before <see cref="Start"/> or while
		/// stopped.
		/// </summary>
		public void RegisterBackend(IInputBackend backend)
		{
			if (backend == null)
			{
				return;
			}

			if (!backend.SupportsThreadedPolling)
			{
				return;
			}

			if (!threadedBackends.Contains(backend))
			{
				threadedBackends.Add(backend);
			}
		}

		/// <summary>Removes a backend from threaded polling.</summary>
		public void UnregisterBackend(IInputBackend backend)
		{
			threadedBackends.Remove(backend);
		}

		/// <summary>Starts the input thread. No-op if already running.</summary>
		public void Start()
		{
			if (running)
			{
				return;
			}

			stopRequested = false;

			thread = new Thread(ThreadMain)
			{
				Name = "Input Poll Thread",

				IsBackground = true,
			};

			running = true;

			thread.Start();
		}

		/// <summary>Stops the input thread and waits for it to exit.</summary>
		public void Stop()
		{
			if (!running)
			{
				return;
			}

			stopRequested = true;

			if (thread != null)
			{
				// Bounded wait; don't hang the main thread on shutdown.

				if (!thread.Join(2000))
				{
					// Thread failed to exit in time — leave it (background
					// thread, will die with the process).
				}

				thread = null;
			}

			running = false;
		}

		private void ThreadMain()
		{
			while (!stopRequested)
			{
				for (int i = 0; i < threadedBackends.Count; i++)
				{
					try
					{
						threadedBackends[i].PollEvents();
					}
					catch (Exception)
					{
						// A backend throwing on the poll thread must not kill
						// the loop. Backends log their own errors.
					}
				}

				Thread.Sleep(pollIntervalMs);
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			Stop();

			threadedBackends.Clear();
		}
	}
}
